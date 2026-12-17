// Formats a package with Prettier and then the Stanza fix, round after round until the text settles,
// so Stanza keeps the last word over Prettier, as `stanza-py format` does under `last-word = "stanza"`.
//   node format.mjs [--check] "<fix command>"
// The fix is `eslint` or `oxlint`, and the script reads its JSON report rather than its exit code alone,
// because both exit with 1 for some failures: oxlint for a configuration it cannot load or a plugin that throws,
// ESLint for a file it cannot parse.
// CONTRIBUTING.md says how `--check` works on a copy and when it exits with 1 or 2.

import { spawnSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmdirSync, rmSync, statSync, symlinkSync, unlinkSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { basename, delimiter, dirname, isAbsolute, join, relative } from 'node:path';

/** A round that changes a settled text changes it back, so three rounds tell a settled text from one that never settles. */
const maxRounds = 3;

const args = process.argv.slice(2);
const check = args.includes('--check');
const fixCommand = args.find((arg) => arg !== '--check');

if (fixCommand === undefined) {
	console.error('Usage: node format.mjs [--check] "<fix command>"');
	process.exit(2);
}

const root = process.cwd();
const bin = join(root, 'node_modules', '.bin');
// The tools pick their output by color settings, CI and agent variables, so the script clears those for one output alike.
const { CLICOLOR_FORCE, GITHUB_ACTIONS, CLAUDECODE, AGENT, AI_AGENT, ...inherited } = process.env;
const env = { ...inherited, NO_COLOR: '1', FORCE_COLOR: '0', PATH: [bin, process.env.PATH].join(delimiter) };
const fixWords = fixCommand.trim().split(/\s+/u);
const fixProgram = fixWords[0];

/** The links and the directory a check made, which the script removes as it exits; an interrupt can leave them behind. */
let temporary;
const links = [];

function cleanUp() {
	// A link goes first, so removing the copy never reaches into the folders it links.
	for (const link of links.splice(0)) {
		try {
			rmdirSync(link);
		} catch {
			try {
				unlinkSync(link);
			} catch {
				// The link is gone already.
			}
		}
	}

	if (temporary !== undefined) {
		rmSync(temporary, { recursive: true, force: true });
		temporary = undefined;
	}
}

process.on('exit', cleanUp);

// An error of the script itself exits with 2, never with 1, which means files would change.
process.on('uncaughtException', (error) => {
	console.error(error);
	process.exit(2);
});

function fail(message, output = '') {
	process.stderr.write(output === '' || output.endsWith('\n') ? output : `${output}\n`);
	console.error(message);
	process.exit(2);
}

/** Fails when a command's program is not installed in the package, so a missing one never reads as a finding. */
function assertInstalled(command) {
	const program = command.trim().split(/\s+/u)[0];
	const names = process.platform === 'win32' ? [`${program}.cmd`, `${program}.exe`, program] : [program];

	if (!names.some((name) => existsSync(join(bin, name)))) {
		fail(`\`${program}\` is not installed in ${bin}; run \`npm ci\` first.`);
	}
}

/** Runs a command in a directory, and stops the script when the tool could not run or was ended before it exited. */
function run(command, cwd) {
	const result = spawnSync(command, { cwd, env, shell: true, encoding: 'utf8', maxBuffer: Infinity });
	const output = `${result.stdout ?? ''}${result.stderr ?? ''}`;

	if (result.error !== undefined) {
		fail(`\`${command}\` could not run: ${result.error.code ?? result.error.message}.`, output);
	}

	if (result.status === null) {
		fail(`\`${command}\` was ended by ${result.signal ?? 'an unknown cause'}.`, output);
	}

	return { ...result, output };
}

/** Runs Prettier, which may exit only with 0. */
function runPrettier(cwd) {
	const result = run('prettier --write .', cwd);

	if (result.status !== 0) {
		fail(`Prettier failed with exit code ${result.status}.`, result.output);
	}
}

/** Parses a JSON report, or fails when the fix printed none it could read, as when it could not load its configuration. */
function parseReport(command, result) {
	try {
		return JSON.parse(result.stdout);
	} catch {
		return fail(`\`${command}\` printed no JSON report it could read; its output above says why.`, result.output);
	}
}

/**
 * Counts the findings of an oxlint report, and fails on a diagnostic without a rule code, such as a plugin that threw,
 * and on a report of no file read, which oxlint gives with exit code 1 as it gives findings.
 */
function countOxlintFindings(command, result) {
	const report = parseReport(command, result);

	if (!Array.isArray(report?.diagnostics) || !Number.isInteger(report.number_of_files)) {
		fail(`\`${command}\` printed a JSON report the script does not know.`, result.output);
	}

	if (report.diagnostics.some((diagnostic) => typeof diagnostic?.code !== 'string' || diagnostic.code === '')) {
		fail(`\`${command}\` reported an error that is no finding, such as a plugin that threw.`, result.output);
	}

	if (report.number_of_files < 1) {
		fail(`\`${command}\` found no file to read.`, result.output);
	}

	return report.diagnostics.length;
}

/**
 * Counts the findings of an ESLint report, and fails on a report of no file
 * and on a message without a rule, such as a file ESLint cannot parse or an unused disable directive.
 */
function countEslintFindings(command, result, cwd) {
	const report = parseReport(command, result);

	if (!Array.isArray(report) || !report.every((file) => Array.isArray(file?.messages))) {
		fail(`\`${command}\` printed a JSON report the script does not know.`, result.output);
	}

	if (report.length === 0) {
		fail(`\`${command}\` found no file to read.`);
	}

	const ruleless = report.flatMap((file) =>
		file.messages
			.filter((message) => message?.fatal === true || typeof message?.ruleId !== 'string' || message.ruleId === '')
			.map((message) => ({ file, message })),
	);

	if (ruleless.length > 0) {
		// A path in the copy means nothing after the script removes it, so a line names the file from the package.
		const lines = ruleless.map(({ file, message }) => {
			const path = isAbsolute(String(file.filePath)) ? relative(cwd, file.filePath) : file.filePath;

			return `${path}:${message?.line ?? 0}:${message?.column ?? 0}: ${message?.message ?? 'a message the script cannot read'}`;
		});
		const fatal = ruleless.some(({ message }) => message?.fatal === true);

		fail(
			fatal
				? 'ESLint could not parse these files.'
				: 'ESLint reported these messages without a rule, such as an unused disable directive; fix or remove what each line names.',
			`${lines.join('\n')}\n`,
		);
	}

	return report.reduce((count, file) => count + file.messages.length, 0);
}

/** Runs the fix, which may exit with 1 only for findings it cannot fix, and reads its JSON report. */
function runFix(cwd) {
	const command = `${fixCommand} ${fixProgram === 'oxlint' ? '--format=json' : '--format json'}`;
	const result = run(command, cwd);
	const findings = fixProgram === 'oxlint' ? countOxlintFindings(command, result) : countEslintFindings(command, result, cwd);

	if (result.status !== 0 && !(result.status === 1 && findings > 0)) {
		fail(`\`${command}\` failed with exit code ${result.status}${findings === 0 ? ' and no finding' : ''}.`, result.output);
	}
}

/** The files Git would track in the package, new ones included, which are the files the two tools may change. */
function readFiles() {
	const result = spawnSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard'], { cwd: root, encoding: 'utf8' });

	if (result.status !== 0) {
		fail('git ls-files failed.', result.stderr);
	}

	return result.stdout.split('\0').filter((file) => file !== '' && existsSync(join(root, file)));
}

function snapshot(directory, files) {
	return new Map(files.map((file) => [file, existsSync(join(directory, file)) ? readFileSync(join(directory, file), 'utf8') : '']));
}

function changedFiles(before, after) {
	return [...before.keys()].filter((file) => before.get(file) !== after.get(file));
}

/** Runs Prettier and the fix until a round changes nothing, and returns the files a last round still changed. */
function settle(directory, files) {
	let previous = snapshot(directory, files);

	for (let round = 1; round <= maxRounds; round += 1) {
		runPrettier(directory);
		runFix(directory);

		const next = snapshot(directory, files);
		const changed = changedFiles(previous, next);

		if (changed.length === 0) {
			return [];
		}

		if (round === maxRounds) {
			return changed;
		}

		previous = next;
	}

	return [];
}

function link(target, path) {
	symlinkSync(target, path, 'junction');
	links.push(path);
}

// The script knows the reports of these two programs only, by their bare names, so any other name never reads as one of them.
if (fixProgram !== 'eslint' && fixProgram !== 'oxlint') {
	fail(`\`${fixCommand}\` runs \`${fixProgram}\`; the fix must run \`eslint\` or \`oxlint\`, by that name.`);
}

// The script reads the report as JSON, so a format the fix sets itself, oxlint's `--silent`, which empties it,
// or ESLint's `--fix-dry-run`, which writes nothing, would make it guess.
if (fixWords.some((word) => /^(?:--format(?:=.*)?|-f.*|--silent|--fix-dry-run)$/u.test(word))) {
	fail(`\`${fixCommand}\` sets an output format, \`--silent\` or \`--fix-dry-run\`; the script sets the JSON format itself.`);
}

assertInstalled('prettier');
assertInstalled(fixProgram);

const files = readFiles();

if (!check) {
	const unsettled = settle(root, files);

	for (const file of unsettled) {
		console.error(`unsettled: ${file}`);
	}

	process.exit(unsettled.length === 0 ? 0 : 1);
}

// Each run takes a directory of its own, so two checks of one package never remove each other's copy.
temporary = mkdtempSync(join(tmpdir(), 'stanza-format-'));

const parent = dirname(root);
const copy = join(temporary, basename(root));

for (const entry of readdirSync(parent, { withFileTypes: true })) {
	if (entry.isDirectory() && entry.name !== basename(root) && entry.name !== '.git') {
		link(join(parent, entry.name), join(temporary, entry.name));
	}
}

mkdirSync(copy);

for (const file of files) {
	mkdirSync(dirname(join(copy, file)), { recursive: true });
	cpSync(join(root, file), join(copy, file));
}

for (const name of ['node_modules', 'dist']) {
	if (existsSync(join(root, name)) && statSync(join(root, name)).isDirectory() && !files.some((file) => file.startsWith(`${name}/`))) {
		link(join(root, name), join(copy, name));
	}
}

const original = snapshot(root, files);
const unsettled = settle(copy, files);
const changed = changedFiles(original, snapshot(copy, files));

for (const file of changed) {
	console.log(`would change: ${file}`);
}

for (const file of unsettled) {
	console.log(`unsettled: ${file}`);
}

console.log(`${changed.length} files would change, ${unsettled.length} unsettled.`);
process.exit(changed.length === 0 && unsettled.length === 0 ? 0 : 1);
