import { Declaration } from 'postcss';
import styledSyntax from 'postcss-styled-syntax';
import ts from 'typescript';

import { createBindings, importedTag } from './emotion-tag.mjs';

/**
 * The property of a standalone interpolation, which the empty-line rules read as a declaration.
 * The `@{` makes it a Less interpolation, so a rule that judges a known property, a duplicate or a value skips it, and so does a sorter of properties.
 * A rule that matches every property or counts declarations still sees it, and the stringifier writes the source, whatever such a rule fixes.
 * A leading `$` would make Stylelint read a Sass variable, and the empty-line rules would lay it out as one.
 */
const interpolationProperty = 'stanza-@{interpolation}';
const memberPath = /^[a-zA-Z_$][\w$]*(?:\??\.[a-zA-Z_$][\w$]*)*$/;
const competitors = { __proto__: null, gap: /gap/i, margin: /margin/i, padding: /padding/i, inset: /inset|^(?:left|top|right|bottom)$/i };
const prefix = 'css`';

/**
 * Picks the text that marks a standalone interpolation for a sorter of properties, or nothing when the source holds every private-use character.
 * The sorter of `stylelint-order` sorts a block as one run unless some node holds a `${` in the whitespace before it, as the upstream parser leaves one.
 * With the marker on each interpolation the sorter ends its run there, so the interpolation stays between its neighbors, and the stringifier drops the marker.
 */
function pickBarrier(source) {
	for (let character = 0xe000; character <= 0xf8ff; character++) {
		if (!source.includes(String.fromCharCode(character))) {
			return '${' + String.fromCharCode(character) + '}';
		}
	}
}

/** Exposes each standalone `${...}` of a template as a node of its own, so a rule sees it as the sibling it is. */
function exposeStandaloneInterpolations(root, restore) {
	const { input } = root.parent.source;
	const barrier = root.parent.raws.stanzaBarrier;

	let valid = true;

	function extract(raw, endOffset) {
		if (!raw?.includes('${')) {
			return;
		}

		const first = raw.search(/\S/);
		const last = raw.trimEnd().length;

		if (!raw.slice(first).startsWith('${')) {
			return;
		}

		const start = endOffset - raw.length + first;
		const end = endOffset - raw.length + last;
		const original = restoreExpressions(raw, input.stanzaExpressions, (from, to) => input.css.slice(from, to));

		if (input.css.slice(endOffset - raw.length, endOffset) !== original) {
			valid = false;
			return;
		}

		const value = original.slice(first, last);
		const raws = { before: raw.slice(0, first) + (barrier ?? ''), stanzaInterpolationRange: [start, end] };

		if (original !== raw) {
			raws.value = { value, raw: raw.slice(first, last) };
		}

		return {
			node: new Declaration({
				prop: interpolationProperty,
				value,
				raws,
				source: { input, start: position(input, start), end: endPosition(input, end) },
			}),

			after: raw.slice(last),
		};
	}

	const base = root.raws.styledSyntaxRangeStart - prefix.length;
	const nodes = [root];

	root.walk((node) => nodes.push(node));

	for (const node of nodes) {
		// A marker can span several script lines, so take positions from the original input.
		const { start, end: last } = node.source;

		node.source.start = position(input, base + start.offset);

		if (last) {
			// The upstream declaration ends on its last character. Stylelint includes it in the column but excludes the end offset.
			const offset = base + last.offset + Number(node.type === 'decl');
			node.source.end = node === root ? position(input, offset) : endPosition(input, offset);
		}

		// Restore selectors and their raw spellings with comments before Stylelint sees either one.
		for (const fields of [node, node.raws, node.raws.selector, node.raws.value, node.raws.params]) {
			for (const [key, value] of Object.entries(fields ?? {})) {
				if (typeof value === 'string') {
					fields[key] = restore(value);
				}
			}
		}

		if (node.type === 'decl') {
			const value = restoreExpressions(node.value, input.stanzaExpressions, (from, to) => input.css.slice(from, to));

			if (value !== node.value) {
				// Literal comparisons use the source. A value parser reads the raw spelling with the JavaScript hidden.
				node.raws.stanzaDeclaration = node.toString();
				node.raws.value = { value, raw: node.raws.value?.raw ?? node.value };
				node.value = value;
			}
		}

		// The upstream stringifier writes a BOM for the template only when the template itself starts with one.
		const { hasBOM } = node.source.input;
		node.source.input = hasBOM === input.hasBOM ? input : Object.assign(Object.create(input), { hasBOM });

		// PostCSS puts a property prefix in the preceding whitespace but starts the source range on the prefix.
		if (node.type === 'decl' && node.raws.before.includes('${') && /[_*]$/.test(node.raws.before)) {
			node.prop = node.raws.before.slice(-1) + node.prop;
			node.raws.before = node.raws.before.slice(0, -1);
		}

		node.raws.stanzaProperty = node.prop;
		const before = node.source?.start && extract(node.raws.before, node.source.start.offset);

		if (before) {
			node.parent.insertBefore(node, before.node);
			node.raws.before = before.after;
		}

		const end = node.type === 'root' ? node.raws.styledSyntaxRangeEnd : node.source?.end && node.source.end.offset - 1;
		const after = node.nodes && end !== undefined && extract(node.raws.after, end);

		if (after) {
			node.append(after.node);
			node.raws.after = after.after;
		}
	}

	return valid;
}

/** The parser accepts styled.div and styled(Component), including their attrs calls. */
function factory(expression) {
	if (ts.isPropertyAccessExpression(expression) || (ts.isCallExpression(expression) && expression.arguments.length)) {
		const tag = expression.expression;

		if (ts.isIdentifier(tag) && tag.text === 'styled') {
			return tag;
		}
	}
}

function templateOf(node) {
	if (ts.isTaggedTemplateExpression(node)) {
		if (ts.isIdentifier(node.tag)) {
			if (['css', 'createGlobalStyle', 'keyframes'].includes(node.tag.text)) {
				return [node.tag, node.template];
			}

			return;
		}

		const target = ts.isCallExpression(node.tag) && ts.isPropertyAccessExpression(node.tag.expression) ? node.tag.expression.expression : node.tag;

		return [factory(target), node.template];
	}

	if (ts.isCallExpression(node) && node.arguments.length && ts.isArrowFunction(node.arguments[0]) && ts.isTemplateLiteral(node.arguments[0].body)) {
		return [factory(node.expression), node.arguments[0].body];
	}
}

/** Pass each bound template to the parser separately so a nested tag is visited only in its own template. */
function mapTags(source, fileName) {
	const bindings = createBindings(source, fileName);
	const { sourceFile } = bindings;

	if (sourceFile.parseDiagnostics.length) {
		return;
	}

	const templates = [];
	const expressions = {};

	let character = 0x4e00;

	// A CJK letter fits inside a selector and starts a valid identifier.
	function nextLetter() {
		while (character <= 0x9fff && source.includes(String.fromCharCode(character))) {
			character++;
		}

		if (character > 0x9fff) {
			throw new RangeError('No unused marker');
		}

		return String.fromCharCode(character++);
	}

	// A dollar at the start of a CSS token, as in [href $= ".pdf"], can disappear during tokenization.
	const dollar = nextLetter();

	function maskTemplate(template) {
		const start = template.getStart(sourceFile) + 1;
		const end = template.end - 1;

		let body = '';
		let cursor = start;

		for (const span of template.templateSpans ?? []) {
			const from = span.pos;
			const to = span.literal.getStart(sourceFile);

			// A member path stays readable. Hide other JavaScript through the CSS fixes, preserving every UTF-16 offset.
			if (memberPath.test(source.slice(from, to))) {
				continue;
			}

			const marker = nextLetter().padEnd(to - from, '_');

			expressions[marker] = [from, to];
			body += source.slice(cursor, from) + marker;
			cursor = to;
		}

		body += source.slice(cursor, end);

		return { start, end, body: body.replace(/\$(?!\{)/g, dollar) };
	}

	function visit(node) {
		const [tag, template] = templateOf(node) ?? [];

		if (tag && importedTag(tag, bindings.checker) === tag.text) {
			templates.push(maskTemplate(template));
		}

		ts.forEachChild(node, visit);
	}

	visit(sourceFile);

	return { expressions, restore: (value) => value.replaceAll(dollar, '$'), templates: templates.sort((left, right) => left.start - right.start) };
}

function endPosition(input, offset) {
	return { ...position(input, offset - 1), offset };
}

function restoreExpressions(value, expressions, render) {
	return value.replace(/[\u4e00-\u9fff]_*/g, (marker) => (expressions[marker] ? render(...expressions[marker]) : marker));
}

function position(input, offset) {
	const { line, col } = input.fromOffset(offset);
	return { offset, line, column: col };
}

/** The synthetic tag keeps the backtick next to the tag even when the script has a comment or space before it. */
function parseTemplate(mapped, { start, end, body }, document, options) {
	const input = document.source.input;

	let root;

	try {
		[root] = styledSyntax.parse(prefix + body + '`', { ...options }).nodes;
	} catch (error) {
		// An interpolated selector with the brace on another line can exhaust the upstream parser's selector tokens.
		if (error instanceof TypeError && body.includes('${')) {
			return;
		}

		if (error.name === 'CssSyntaxError' && error.input?.offset !== undefined) {
			const base = start + Number(body.startsWith('\uFEFF'));
			const offset = base + error.input.offset;
			const reason = mapped.restore(error.reason);

			if (error.input.endOffset === undefined) {
				throw input.error(reason, offset);
			}

			throw input.error(reason, { offset }, { offset: base + error.input.endOffset });
		}

		throw error;
	}

	if (!root || root.raws.styledSyntaxRangeStart !== prefix.length || root.raws.styledSyntaxRangeEnd !== body.length + prefix.length) {
		return;
	}

	delete root.raws.codeBefore;
	delete root.raws.codeAfter;

	root.raws.styledSyntaxRangeStart = start;
	root.raws.styledSyntaxRangeEnd = end;
	root.raws.styledOriginalContent = input.css.slice(start, end);
	root.parent.source.input = input;
	root.parent.raws.stanzaBarrier = document.raws.stanzaBarrier;

	if (!exposeStandaloneInterpolations(root, mapped.restore)) {
		return;
	}

	// Check the same root text Stylelint slices for editor fixes before allowing any rule to change it.
	let original;

	stringify(root, (text) => {
		original = text;
	});

	if (original === root.raws.styledOriginalContent) {
		return root;
	}
}

function parse(input, options) {
	const source = String(input);
	let mapped;

	if (source.includes('`') && source.includes('import')) {
		try {
			mapped = mapTags(source, options?.from);
		} catch {
			// Never fall back to matching by name when TypeScript cannot bind the script.
		}
	}

	const document = styledSyntax.parse('', options);
	const script = document.source.input;

	// PostCSS reports a bare expression for an unknown word and the whole substitution for a Stylelint directive error.
	if (mapped) {
		const error = script.error.bind(script);

		script.stanzaExpressions = mapped.expressions;

		script.error = (message, ...args) =>
			error(
				restoreExpressions(message, script.stanzaExpressions, (from, to) => source.slice(from, to)),
				...args,
			);
	}

	script.css = source;
	script.document = source;
	document.raws.stanzaBarrier = pickBarrier(source);

	let previous;

	for (const range of mapped?.templates ?? []) {
		const root = parseTemplate(mapped, range, document, options);

		if (!root) {
			continue;
		}

		document.append(root);

		if (previous && range.start < previous.raws.styledSyntaxRangeEnd) {
			delete root.raws.styledSyntaxIsComponent;
		} else {
			root.raws.codeBefore = source.slice(previous?.raws.styledSyntaxRangeEnd ?? 0, range.start);
			previous = root;
		}
	}

	if (previous) {
		previous.raws.codeAfter = source.slice(previous.raws.styledSyntaxRangeEnd);
	}

	return document;
}

/** Write a nested template only at its source range. Identical text can belong to another tag or a string. */
function stringify(node, builder) {
	const root = node.root();
	const document = root.parent ?? root;
	const barrier = document.raws.stanzaBarrier;
	const text = document.source.input.css;
	const children = new Map();
	const stack = [];

	for (const item of document.nodes ?? []) {
		while (stack.length && stack.at(-1).raws.styledSyntaxRangeEnd <= item.raws.styledSyntaxRangeStart) {
			stack.pop();
		}

		if (stack.length) {
			children.get(stack.at(-1)).push(item);
		}

		children.set(item, []);
		stack.push(item);
	}

	function substitutions(body, ordered) {
		const file = ts.createSourceFile(document.source.input.file ?? 'a.ts', prefix + body.replaceAll(barrier ?? '', '') + '`', ts.ScriptTarget.Latest);
		const spans = file.statements[0]?.expression?.template?.templateSpans;

		let run = 0;

		const reads = spans?.map((span) => {
			const value = file.text.slice(span.pos, span.literal.getStart(file));
			return [ordered || !(memberPath.test(value.trim()) || ts.isArrowFunction(span.expression)) ? ++run : run, value];
		});

		return file.parseDiagnostics.length ? Symbol() : JSON.stringify(reads?.sort());
	}

	function render(current) {
		const check = { merged: false, css: '' };
		let output = '';

		const nested = children.get(current.root())?.toReversed() ?? [];
		const expressions = document.source.input.stanzaExpressions;

		const { codeBefore = '', codeAfter = '', styledOriginalContent } = current.raws;
		const original = styledOriginalContent ?? text.slice(current.source?.start?.offset, current.source?.end?.offset);

		styledSyntax.stringify(current, (part, cssNode) => {
			function renderRange(start, end) {
				let value = text.slice(start, end);

				if (cssNode?.type === 'decl') {
					for (const child of nested) {
						const from = child.raws.styledSyntaxRangeStart;
						const to = child.raws.styledSyntaxRangeEnd;

						if (start <= from && to <= end) {
							value = value.slice(0, from - start) + render(child) + value.slice(to - start);
						}
					}
				}

				return value;
			}

			// A direct rewrite of the parsed value bypasses the protected raw spelling.
			if (cssNode?.raws.stanzaDeclaration && cssNode.prop === cssNode.raws.stanzaProperty && cssNode.value !== cssNode.raws.value?.value) {
				part = cssNode.raws.stanzaDeclaration + (part.endsWith(';') ? ';' : '');
			}

			// A rule may have changed the synthetic declaration's value. Its JavaScript belongs to the source.
			const range = cssNode?.raws.stanzaInterpolationRange;
			const family = competitors[cssNode?.prop];
			const merged = cssNode?.raws.stanzaProperty && cssNode.prop !== cssNode.raws.stanzaProperty;

			if (range) {
				check.css += text.slice(...range);
				part = renderRange(...range);
			} else if (expressions) {
				check.css += restoreExpressions(part, expressions, (start, end) => text.slice(start, end));
				part = restoreExpressions(part, expressions, renderRange);
			}

			const competes = (other) => other !== cssNode && other.prop && (/^all$|[^\w-]/i.test(other.prop) || family.test(other.prop));

			check.merged ||= merged;
			check.ordered ||= range || (merged && (!family || cssNode.parent?.nodes.some(competes)));
			output += barrier === undefined ? part : part.replaceAll(barrier, '');
		});

		const body = check.css.slice(codeBefore.length, check.css.length - codeAfter.length);
		const unsafe = check.merged && substitutions(body, check.ordered) !== substitutions(original, check.ordered);

		return unsafe ? codeBefore + original + codeAfter : output;
	}

	// The upstream document stringifier restores interpolations by text. Render each outer root with its surrounding script instead.
	const components = node.type === 'document' ? node.nodes.filter((item) => item.raws.styledSyntaxIsComponent) : [];
	let output = components.length ? components.map(render).join('') : render(node);

	if (node.type === 'root') {
		output = output.slice(node.raws.codeBefore?.length ?? 0, output.length - (node.raws.codeAfter?.length ?? 0));
	}

	builder(output);
}

export default { parse, stringify };
