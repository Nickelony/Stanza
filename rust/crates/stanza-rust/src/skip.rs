//! The files that a `mod other;` marked `#[rustfmt::skip]` leaves alone, as `cargo fmt` leaves them.
//!
//! rustfmt never loads the file of a `mod` that carries the skip attribute, or a `cfg_attr` that turns it on,
//! so neither the file nor any module declared inside it is formatted. The file of a module is found by the layout rustc uses.

use std::collections::{HashMap, HashSet, VecDeque};
use std::path::{Path, PathBuf};

use ra_ap_syntax::ast::HasName;
use ra_ap_syntax::{AstNode, Edition, SourceFile, SyntaxNode, ast};
use stanza_core::cli::{Dialects, Skipped};
use stanza_core::prepare_text;

use crate::formatter::source_settings;
use crate::read::has_rustfmt_skip;

// Only a file without a known declaration needs a guess about its directory.
#[derive(Clone, Copy, PartialEq, Eq, Hash)]
enum Layout {
    Beside,
    Inside,
    Inferred,
}

struct ModuleFile {
    path: PathBuf,
    layout: Layout,
}

struct Declaration {
    name: String,
    // Resolve both possible directories before deciding which parent declarations reach the file.
    beside: Option<ModuleFile>,
    inside: Option<ModuleFile>,
    // `Some(false)` when the declaration carries the skip itself, `Some(true)` when an enclosing inline module
    // or the file does, and `None` when nothing marks it.
    marked: Option<bool>,
}

impl Declaration {
    fn child(&self, layout: Layout) -> Option<&ModuleFile> {
        match layout {
            Layout::Beside => self.beside.as_ref(),
            Layout::Inside => self.inside.as_ref(),
            Layout::Inferred => self.inside.as_ref().or(self.beside.as_ref()),
        }
    }
}

// The same source file can supply children beside it and below its stem in a single run.
#[derive(Clone, Copy, PartialEq, Eq, Hash)]
struct Context {
    file: usize,
    layout: Layout,
    edition: Edition,
}

struct Edge {
    declaration: usize,
    target: Context,
}

#[derive(Default)]
struct Modules {
    // A known layout rules out guessing a second one for the same file in another edition.
    paths: Vec<PathBuf>,
    roots: Vec<Vec<Context>>,
    targets: HashSet<Context>,
    // A path attribute or directory link can take a declaration outside its crate without changing its edition.
    declarations: HashMap<(usize, Edition), Vec<Declaration>>,
    children: HashMap<Context, Vec<Edge>>,
}

impl Modules {
    // Start with the listed paths. Discover other files only through actual module declarations.
    // A context is expanded once, including when a link or a parent step leads back to it.
    fn read(files: &[PathBuf], dialects: &mut Dialects) -> Self {
        let mut graph = Self::default();
        let mut indices = HashMap::new();
        let mut targets = HashSet::new();

        for path in files {
            let Some(file) = file_index(&mut indices, &mut graph.paths, path) else {
                continue;
            };
            if file == graph.roots.len() {
                graph.roots.push(Vec::new());
            }
            let (edition, target) = source_settings(path, dialects, Some(&mut targets));
            let layout = match path.file_name().and_then(|name| name.to_str()) {
                Some("lib.rs" | "main.rs" | "mod.rs") => Layout::Beside,
                _ if target => Layout::Beside,
                _ => Layout::Inferred,
            };
            let root = Context {
                file,
                layout,
                edition,
            };
            if target {
                graph.targets.insert(root);
            }
            if !graph.roots[file].contains(&root) {
                graph.roots[file].push(root);
            }
        }

        let mut queue: VecDeque<_> = graph.roots.iter().flatten().copied().collect();
        while let Some(parent) = queue.pop_front() {
            if graph.children.contains_key(&parent) {
                continue;
            }

            let declarations = graph
                .declarations
                .entry((parent.file, parent.edition))
                .or_insert_with(|| declared_modules(&graph.paths[parent.file], parent.edition));
            let mut children = Vec::new();
            for (declaration, module) in declarations.iter().enumerate() {
                let Some(child) = module.child(parent.layout) else {
                    continue;
                };
                let Some(file) = file_index(&mut indices, &mut graph.paths, &child.path) else {
                    continue;
                };

                let target = Context {
                    file,
                    layout: child.layout,
                    edition: parent.edition,
                };
                children.push(Edge {
                    declaration,
                    target,
                });
                queue.push_back(target);
            }
            graph.children.insert(parent, children);
        }
        graph
    }

    // Count resolved children from the leaves up. A missing declaration or a cycle leaves its
    // parents incomplete, so a competing root whose whole tree resolves takes precedence.
    fn complete_layouts(&self) -> HashSet<Context> {
        let mut parents: HashMap<Context, Vec<Context>> = HashMap::new();
        let mut remaining = HashMap::new();
        let mut ready = VecDeque::new();
        for (&context, children) in &self.children {
            let count = self.declarations[&(context.file, context.edition)].len();
            remaining.insert(context, count);
            if count == 0 {
                ready.push_back(context);
            }
            for child in children {
                parents.entry(child.target).or_default().push(context);
            }
        }

        let mut complete = HashSet::new();
        while let Some(child) = ready.pop_front() {
            complete.insert(child);
            for parent in parents.remove(&child).unwrap_or_default() {
                let count = remaining.get_mut(&parent).expect("a known parent");
                *count -= 1;
                if *count == 0 {
                    ready.push_back(parent);
                }
            }
        }
        complete
    }

    // Strongly connected components of file names, in parent-first order. Two files can each
    // name the other as a child even though the actual layouts form an acyclic tree.
    fn components(&self) -> Vec<Vec<usize>> {
        let mut children = vec![Vec::new(); self.paths.len()];
        let mut parents = vec![Vec::new(); self.paths.len()];
        for (context, edges) in &self.children {
            for edge in edges {
                children[context.file].push(edge.target.file);
                parents[edge.target.file].push(context.file);
            }
        }

        let mut seen = vec![false; self.paths.len()];
        let mut order = Vec::new();
        for root in (0..self.roots.len()).rev() {
            let mut stack = vec![(root, false)];
            while let Some((file, finished)) = stack.pop() {
                if finished {
                    order.push(file);
                } else if !seen[file] {
                    seen[file] = true;
                    stack.push((file, true));
                    stack.extend(children[file].iter().map(|&child| (child, false)));
                }
            }
        }

        let mut groups = Vec::new();
        seen.fill(false);
        for file in order.into_iter().rev() {
            if seen[file] {
                continue;
            }
            let mut group = Vec::new();
            let mut stack = vec![file];
            while let Some(next) = stack.pop() {
                if !seen[next] {
                    seen[next] = true;
                    group.push(next);
                    stack.extend(&parents[next]);
                }
            }
            groups.push(group);
        }
        groups
    }
}

fn file_index(
    indices: &mut HashMap<PathBuf, usize>,
    paths: &mut Vec<PathBuf>,
    path: &Path,
) -> Option<usize> {
    let key = module_path(path)?;
    Some(*indices.entry(key).or_insert_with(|| {
        paths.push(path.to_path_buf());
        paths.len() - 1
    }))
}

/// Follows module declarations through listed and unlisted files, reporting only listed paths.
/// A file link keeps its own directory for resolution, but every spelling shares the skip.
#[must_use]
pub fn skipped_files(files: &[PathBuf]) -> Vec<Skipped> {
    skipped_files_with(files, &mut Dialects::new())
}

pub(crate) fn skipped_files_with(files: &[PathBuf], dialects: &mut Dialects) -> Vec<Skipped> {
    let mut listed: HashMap<PathBuf, Vec<&PathBuf>> = HashMap::new();
    for file in files {
        if let Ok(canonical) = file.canonicalize() {
            listed.entry(canonical).or_default().push(file);
        }
    }

    let graph = Modules::read(files, dialects);
    let complete = graph.complete_layouts();
    let mut reached = vec![false; graph.paths.len()];
    let mut seen = HashSet::new();
    let mut skipped = Vec::new();
    let mut queue = VecDeque::new();

    for group in graph.components() {
        let roots: Vec<_> = group
            .into_iter()
            .filter_map(|file| graph.roots.get(file).map(|aliases| (file, aliases)))
            .collect();
        let resolves = |aliases: &[Context]| aliases.iter().any(|root| complete.contains(root));
        let viable = roots
            .iter()
            .any(|(file, aliases)| !reached[*file] && resolves(aliases));

        // A listed Cargo target remains a root even when a different crate reaches it as a module.
        // Seed all editions of each plausible root before any of them can hide another.
        for (file, aliases) in roots {
            let plausible = !reached[file] && (!viable || resolves(aliases));
            for &root in aliases {
                if plausible || graph.targets.contains(&root) {
                    queue.push_back((root, false));
                }
            }
        }

        while let Some((parent, inherited)) = queue.pop_front() {
            if !seen.insert((parent, inherited)) {
                continue;
            }
            reached[parent.file] = true;
            for edge in &graph.children[&parent] {
                let declaration =
                    &graph.declarations[&(parent.file, parent.edition)][edge.declaration];
                let skip = inherited || declaration.marked.is_some();
                queue.push_back((edge.target, skip));

                if skip
                    && let Ok(canonical) = graph.paths[edge.target.file].canonicalize()
                    && let Some(paths) = listed.remove(&canonical)
                {
                    let reason = declaration.reason(&graph.paths[parent.file]);
                    skipped.extend(paths.into_iter().map(|path| Skipped {
                        path: path.clone(),
                        reason: reason.clone(),
                    }));
                }
            }
        }
    }

    skipped
}

impl Declaration {
    fn reason(&self, parent: &Path) -> String {
        if self.marked == Some(false) {
            format!(
                "`mod {};` in {} is marked rustfmt::skip, which leaves the file it names alone",
                self.name,
                parent.display()
            )
        } else {
            format!(
                "`mod {};` in {} lies inside a module that is marked rustfmt::skip",
                self.name,
                parent.display()
            )
        }
    }
}

// Keep the file link itself, since its name and directory decide where a child is found.
fn module_path(file: &Path) -> Option<PathBuf> {
    Some(
        std::fs::canonicalize(directory_of(file))
            .ok()?
            .join(file.file_name()?),
    )
}

// Every out-of-line module of a file whose file exists, with the inline modules around it taken into account.
fn declared_modules(file: &Path, edition: Edition) -> Vec<Declaration> {
    let Ok(text) = std::fs::read_to_string(file) else {
        return Vec::new();
    };

    let text = prepare_text(&text);
    let parse = SourceFile::parse(&text, edition);
    let root = parse.syntax_node();
    let file_skipped = has_rustfmt_skip(&root);

    root.descendants()
        .filter_map(ast::Module::cast)
        .filter(|module| module.item_list().is_none())
        .flat_map(|module| resolve(file, &module, file_skipped, edition))
        .collect()
}

// A node is skipped by its own attribute, or by an inner attribute that rust-analyzer files under its item list.
fn skips(node: &SyntaxNode) -> bool {
    has_rustfmt_skip(node)
        || ast::Module::cast(node.clone())
            .and_then(|module| module.item_list())
            .is_some_and(|list| has_rustfmt_skip(list.syntax()))
}

// How a skip reaches a declaration: its own attribute, an enclosing inline module, or the inner attribute of its file.
fn mark(node: &SyntaxNode, file_skipped: bool) -> Option<bool> {
    if skips(node) {
        return Some(false);
    }

    let enclosed = node
        .ancestors()
        .skip(1)
        .filter_map(ast::Module::cast)
        .any(|module| module.item_list().is_some() && skips(module.syntax()));

    (enclosed || file_skipped).then_some(true)
}

// A conditional path can supplement a direct path or the usual module name.
// Only cfg_attr contains more attributes. Its predicate never names a module.
fn path_attributes(node: &SyntaxNode, edition: Edition) -> Vec<Option<String>> {
    let mut paths = Vec::new();
    let mut fallback = None;
    let mut pending: Vec<_> = node
        .children()
        .filter_map(ast::Attr::cast)
        .filter_map(|attr| attr.meta())
        .map(|meta| (meta, false))
        .collect();
    while let Some((meta, conditional)) = pending.pop() {
        match meta {
            ast::Meta::CfgAttrMeta(cfg) => pending.extend(cfg.metas().map(|item| (item, true))),
            ast::Meta::TokenTreeMeta(_) => {
                if let Some(cfg) = raw_cfg_attr(&meta, edition) {
                    pending.extend(cfg.metas().map(|item| (item, true)));
                }
            }
            ast::Meta::KeyValueMeta(meta) => {
                if let Some(path) = path_literal(&meta) {
                    if conditional {
                        paths.push(Some(path));
                    } else {
                        fallback = Some(path);
                    }
                }
            }
            _ => {}
        }
    }
    paths.push(fallback);
    paths
}

// rust-analyzer leaves r#cfg_attr as a token tree. Reparse the attribute with the
// plain spelling at every depth, changing only whole identifiers so literals stay intact.
fn raw_cfg_attr(meta: &ast::Meta, edition: Edition) -> Option<ast::CfgAttrMeta> {
    let (name, tree) = meta.as_simple_call()?;
    if name != "r#cfg_attr" {
        return None;
    }
    let mut text = String::from("#[cfg_attr");
    for token in tree
        .syntax()
        .descendants_with_tokens()
        .filter_map(|element| element.into_token())
    {
        text.push_str(match token.text() {
            "r#cfg_attr" => "cfg_attr",
            other => other,
        });
    }
    text.push_str("] mod item;");
    let root = SourceFile::parse(&text, edition).syntax_node();
    let attr = root.descendants().find_map(ast::Attr::cast)?;
    match attr.meta()? {
        ast::Meta::CfgAttrMeta(cfg) => Some(cfg),
        _ => None,
    }
}

fn path_literal(meta: &ast::KeyValueMeta) -> Option<String> {
    if !matches!(
        meta.path()?.syntax().text().to_string().as_str(),
        "path" | "r#path"
    ) {
        return None;
    }
    let ast::Expr::Literal(literal) = meta.expr()? else {
        return None;
    };
    let ast::LiteralKind::String(path) = literal.kind() else {
        return None;
    };
    Some(path.value().ok()?.into_owned())
}

fn directory_of(file: &Path) -> &Path {
    file.parent()
        .filter(|parent| !parent.as_os_str().is_empty())
        .unwrap_or_else(|| Path::new("."))
}

// A missing enclosing directory rules out relative children, but an absolute
// path on a later inline module or the declaration itself starts a new search.
fn child_path(directory: Option<&Path>, child: &str) -> Option<PathBuf> {
    let child = Path::new(child);
    if child.is_absolute() {
        Some(child.to_path_buf())
    } else {
        Some(directory?.join(child))
    }
}

fn directory_key(parent: Option<&Path>, child: &str) -> Option<PathBuf> {
    child_path(parent, child)?
        .canonicalize()
        .ok()
        .filter(|directory| directory.is_dir())
}

// A path on the first inline module starts beside the file, just as a path on a top-level declaration does.
// A path further inside starts in the directory of the enclosing inline module.
fn resolve(
    file: &Path,
    module: &ast::Module,
    file_skipped: bool,
    edition: Edition,
) -> Vec<Declaration> {
    let node = module.syntax();
    let Some(name) = module.name() else {
        return Vec::new();
    };
    let name = name.text().trim_start_matches("r#").to_string();
    let marked = mark(node, file_skipped);
    let mut inline: Vec<_> = node
        .ancestors()
        .skip(1)
        .filter_map(ast::Module::cast)
        .filter(|module| module.item_list().is_some())
        .collect();
    inline.reverse();

    let base = directory_of(file);
    let inside = base.join(file.file_stem().unwrap_or_default());
    let mut directories = vec![(Some(base.to_path_buf()), Some(inside))];
    for (index, module) in inline.iter().enumerate() {
        let Some(identifier) = module.name() else {
            return Vec::new();
        };
        let identifier = identifier.text().to_string();
        let paths = path_attributes(module.syntax(), edition);
        let mut next = std::collections::BTreeSet::new();
        for (beside, inside) in directories {
            for path in &paths {
                #[cfg(test)]
                DIRECTORY_STEPS.set(DIRECTORY_STEPS.get() + 1);
                let directory = path
                    .as_deref()
                    .unwrap_or_else(|| identifier.trim_start_matches("r#"));
                let from = if index == 0 && path.is_some() {
                    &beside
                } else {
                    &inside
                };
                // Resolve parent steps through links before comparing directories.
                let left = directory_key(beside.as_deref(), directory);
                let right = if &beside == from {
                    left.clone()
                } else {
                    directory_key(from.as_deref(), directory)
                };
                if left.is_some() || right.is_some() {
                    next.insert((left, right));
                }
            }
        }
        // Keep a single starting point for absolute paths if every directory is missing.
        if next.is_empty() {
            next.insert((None, None));
        }
        directories = next.into_iter().collect();
    }

    let declaration = |beside, inside| Declaration {
        name: name.clone(),
        beside,
        inside,
        marked,
    };
    let mut candidates = Vec::new();
    let paths = path_attributes(node, edition);
    for (beside, inside) in directories {
        for path in &paths {
            let from = if inline.is_empty() && path.is_some() {
                &beside
            } else {
                &inside
            };
            let beside = find_module(beside.as_deref(), &name, path.as_deref());
            let inside = find_module(from.as_deref(), &name, path.as_deref());
            if beside.is_some() || inside.is_some() {
                candidates.push(declaration(beside, inside));
            }
        }
    }
    // An unresolved declaration still makes a competing layout incomplete.
    if candidates.is_empty() {
        candidates.push(declaration(None, None));
    }
    candidates
}

fn find_module(directory: Option<&Path>, name: &str, path: Option<&str>) -> Option<ModuleFile> {
    let path = if let Some(path) = path {
        child_path(directory, path)?
    } else {
        let directory = directory?;
        let path = directory.join(format!("{name}.rs"));
        if path.is_file() {
            return Some(ModuleFile {
                path,
                layout: Layout::Inside,
            });
        }
        directory.join(name).join("mod.rs")
    };
    path.is_file().then_some(ModuleFile {
        path,
        layout: Layout::Beside,
    })
}

#[cfg(test)]
thread_local! {
    static DIRECTORY_STEPS: std::cell::Cell<usize> = const { std::cell::Cell::new(0) };
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::fs;

    struct Tree(PathBuf);

    impl Tree {
        fn new(name: &str) -> Self {
            let path =
                std::env::temp_dir().join(format!("stanza-skip-{}-{name}", std::process::id()));

            let _ = fs::remove_dir_all(&path);
            fs::create_dir_all(&path).expect("a scratch directory can be made");

            Self(path)
        }

        fn file(&self, name: &str, text: &str) -> PathBuf {
            let path = self.0.join(name);

            fs::create_dir_all(path.parent().expect("a parent")).expect("a directory can be made");
            fs::write(&path, text).expect("a file can be written");

            path
        }
    }

    impl Drop for Tree {
        fn drop(&mut self) {
            let _ = fs::remove_dir_all(&self.0);
        }
    }

    fn names(skipped: &[Skipped]) -> Vec<String> {
        let mut names: Vec<String> = skipped
            .iter()
            .map(|skipped| {
                skipped
                    .path
                    .file_name()
                    .expect("a name")
                    .to_string_lossy()
                    .into_owned()
            })
            .collect();

        names.sort();
        names
    }

    #[test]
    fn a_skipped_mod_leaves_its_file_and_the_modules_inside_it() {
        let tree = Tree::new("nested");

        let root = tree.file("lib.rs", "#[rustfmt::skip]\nmod a;\nmod b;\n");
        let a = tree.file("a.rs", "mod deep;\n");
        let deep = tree.file("a/deep.rs", "fn f() {}\n");
        let b = tree.file("b.rs", "fn g() {}\n");

        let skipped = skipped_files(&[root, a, deep, b]);

        assert_eq!(names(&skipped), ["a.rs", "deep.rs"]);
        assert!(skipped[0].reason.contains("`mod a;` in "));
        assert!(skipped[0].reason.contains("marked rustfmt::skip"));
    }

    #[test]
    fn a_cfg_attr_skip_counts_and_a_cfg_attr_with_another_attribute_does_not() {
        let tree = Tree::new("cfg-attr");

        let root = tree.file(
            "lib.rs",
            "#[cfg_attr(feature = \"x\", rustfmt::skip)]\nmod a;\n#[cfg_attr(feature = \"x\", inline)]\nmod b;\n",
        );

        let a = tree.file("a.rs", "");
        let b = tree.file("b.rs", "");

        assert_eq!(names(&skipped_files(&[root, a, b])), ["a.rs"]);
    }

    #[test]
    fn a_module_file_is_found_as_rustc_finds_it() {
        let tree = Tree::new("layouts");

        let root = tree.file("main.rs", "#[rustfmt::skip]\nmod folder;\n#[rustfmt::skip]\nmod inline {\n    #[rustfmt::skip]\n    mod inner;\n}\n");
        let folder = tree.file("folder/mod.rs", "#[rustfmt::skip]\nmod child;\n");
        let child = tree.file("folder/child.rs", "");
        let inner = tree.file("inline/inner.rs", "");

        let skipped = skipped_files(&[root, folder, child, inner]);

        assert_eq!(names(&skipped), ["child.rs", "inner.rs", "mod.rs"]);
    }

    #[test]
    fn a_module_of_a_file_that_is_no_root_lives_in_its_own_directory() {
        let tree = Tree::new("non-root");

        let parent = tree.file("parent.rs", "#[rustfmt::skip]\nmod child;\n");
        let child = tree.file("parent/child.rs", "");
        let sibling = tree.file("child.rs", "");

        assert_eq!(
            names(&skipped_files(&[parent, child, sibling.clone()])),
            ["child.rs"]
        );
        assert!(sibling.is_file());
    }

    #[test]
    fn a_path_attribute_names_the_file() {
        let tree = Tree::new("path");

        let root = tree.file(
            "lib.rs",
            "#[rustfmt::skip]\n#[path = \"elsewhere/x.rs\"]\nmod a;\n",
        );
        let x = tree.file("elsewhere/x.rs", "");
        let a = tree.file("a.rs", "");

        assert_eq!(names(&skipped_files(&[root, x, a])), ["x.rs"]);
    }

    #[test]
    fn a_module_inside_a_skipped_inline_module_is_skipped() {
        let tree = Tree::new("enclosing");

        let root = tree.file(
            "lib.rs",
            "#[rustfmt::skip]
mod inline {
    mod inner;
}

mod open {
    mod other;
}
",
        );
        let inner = tree.file("inline/inner.rs", "");
        let other = tree.file("open/other.rs", "");

        let skipped = skipped_files(&[root, inner, other]);

        assert_eq!(names(&skipped), ["inner.rs"]);
        assert!(
            skipped[0]
                .reason
                .contains("lies inside a module that is marked rustfmt::skip")
        );
    }

    #[test]
    fn the_modules_of_a_file_with_an_inner_skip_are_skipped() {
        let tree = Tree::new("inner-attribute");

        let root = tree.file(
            "lib.rs",
            "mod a;
mod c;
",
        );
        let a = tree.file(
            "a.rs",
            "#![rustfmt::skip]
mod b;
",
        );
        let b = tree.file("a/b.rs", "");
        let c = tree.file("c.rs", "");

        assert_eq!(names(&skipped_files(&[root, a, b, c])), ["b.rs"]);
    }

    #[test]
    fn a_path_attribute_inside_an_inline_module_starts_below_the_directory_of_the_file() {
        let tree = Tree::new("path-inline");

        let a = tree.file(
            "a.rs",
            "mod inline {
    #[rustfmt::skip]
    #[path = \"x.rs\"]
    mod m;
}
",
        );
        let right = tree.file("a/inline/x.rs", "");
        let wrong = tree.file("inline/x.rs", "");

        let skipped = skipped_files(&[a, right.clone(), wrong]);

        assert_eq!(skipped.len(), 1);
        assert_eq!(skipped[0].path, right);
    }

    #[test]
    fn an_inner_skip_of_an_inline_module_reaches_the_modules_inside_it() {
        let tree = Tree::new("inline-inner");

        let root = tree.file(
            "lib.rs",
            "mod i {
    #![rustfmt::skip]
    mod j;
}
mod k;
",
        );
        let j = tree.file("i/j.rs", "");
        let k = tree.file("k.rs", "");

        assert_eq!(names(&skipped_files(&[root, j, k])), ["j.rs"]);
    }

    #[test]
    fn an_unmarked_mod_and_a_file_that_is_not_there_skip_nothing() {
        let tree = Tree::new("plain");

        let root = tree.file("lib.rs", "mod a;\n#[rustfmt::skip]\nmod missing;\n");
        let a = tree.file("a.rs", "");

        assert!(skipped_files(&[root, a]).is_empty());
    }

    #[test]
    fn equivalent_directory_paths_expand_once_per_inline_module() {
        let tree = Tree::new("directory-aliases");
        tree.file("a/keep", "");
        tree.file("b/keep", "");
        tree.file("generated.rs", "");
        let depth = 8;
        let nested = r#"#[cfg_attr(all(), path = "a/..")]
#[cfg_attr(any(), path = "b/..")]
mod f {
"#
        .repeat(depth);
        let end = "}".repeat(depth);
        let root = tree.file(
            "lib.rs",
            &format!("#[rustfmt::skip]\n{nested}#[path = \"generated.rs\"] mod g;\n{end}"),
        );
        DIRECTORY_STEPS.set(0);
        let declarations = declared_modules(&root, Edition::CURRENT);
        assert_eq!(DIRECTORY_STEPS.get(), depth * 3);
        assert_eq!(declarations.len(), 1);
        assert!(declarations[0].marked.is_some());
        assert!(declarations[0].beside.is_some());
    }

    #[cfg(unix)]
    #[test]
    fn a_parent_step_after_a_directory_link_uses_the_target_directory() {
        let tree = Tree::new("linked-directory");
        let root = tree.file(
            "lib.rs",
            r#"#[rustfmt::skip]
#[cfg_attr(all(), path = "alias/..")]
mod f { mod g; }
"#,
        );
        tree.file("actual/nested/keep", "");
        std::os::unix::fs::symlink("actual/nested", tree.0.join("alias")).unwrap();
        let right = tree.file("actual/g.rs", "");
        let wrong = tree.file("g.rs", "");
        let skipped = skipped_files(&[root, right.clone(), wrong]);
        assert_eq!(skipped.len(), 1);
        assert_eq!(skipped[0].path, right);
    }
}
