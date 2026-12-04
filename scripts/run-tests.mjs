#!/usr/bin/env node
/**
 * Runs every `tests/**\/*.test.mjs` under the current package with Node's own test runner.
 *
 * This exists for two reasons.
 *
 * `node --test "tests/**\/*.test.mjs"` only expands the glob itself from Node 21 onwards. On
 * Node 20 — which this project supports — the quoted pattern is taken as a literal file name,
 * nothing matches, and the run fails. Listing the files here gives every supported Node the same
 * command, and keeps a shell's own globbing out of it on Windows.
 *
 * And on GitHub Actions a failure is repeated as an `::error::` annotation. A red job otherwise
 * says "exit code 1" and nothing else until somebody opens the log, and the log is the one part
 * of a public repository's CI that cannot be read without signing in.
 */

import { spawn } from 'node:child_process';
import { existsSync, readdirSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';

const root = join(process.cwd(), 'tests');

const collect = (directory) =>
  readdirSync(directory)
    .sort()
    .flatMap((name) => {
      const full = join(directory, name);
      if (statSync(full).isDirectory()) return collect(full);
      return name.endsWith('.test.mjs') ? [full] : [];
    });

const files = existsSync(root) ? collect(root) : [];

if (files.length === 0) {
  // A package that claims to have tests and runs none must fail, not pass quietly.
  console.error(`No *.test.mjs files under ${relative(process.cwd(), root) || root}.`);
  process.exit(1);
}

const child = spawn(process.execPath, ['--test', ...files], { stdio: ['inherit', 'pipe', 'inherit'] });

let output = '';
child.stdout.on('data', (chunk) => {
  process.stdout.write(chunk);
  output += chunk.toString('utf8');
});

child.on('close', (code) => {
  if (code !== 0 && process.env['GITHUB_ACTIONS'] === 'true') annotate(output);
  process.exit(code ?? 1);
});

/**
 * One annotation per failing test, carrying the first lines of its failure.
 *
 * The runner prints a "failing tests" section at the end, each entry starting with ✖. Workflow
 * commands are single-line, so newlines travel as %0A; GitHub shows at most ten per step, which
 * is also about as many as anyone reads.
 */
function annotate(text) {
  const marker = text.lastIndexOf('failing tests:');
  const section = marker === -1 ? text : text.slice(marker);
  const blocks = section.split(/\n(?=✖ )/).filter((block) => block.startsWith('✖ '));

  const escape = (value) => value.replaceAll('%', '%25').replaceAll('\r', '').replaceAll('\n', '%0A');
  const where = relative(join(process.cwd(), '..', '..'), process.cwd()).replaceAll('\\', '/');

  for (const block of blocks.slice(0, 10)) {
    const lines = block.split('\n');
    const title = lines[0].replace(/^✖ /, '').replace(/ \([\d.]+ms\)$/, '');
    const detail = lines
      .slice(1)
      .map((line) => line.trimEnd())
      .filter((line) => line.trim() !== '' && !/^\s+at /.test(line))
      .slice(0, 14)
      .join('\n');

    console.log(
      `::error title=${escape(`${where}: ${title}`).replaceAll(',', '%2C')}::${escape(detail || title)}`,
    );
  }
}
