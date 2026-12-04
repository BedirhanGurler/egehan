#!/usr/bin/env node
/**
 * Runs every `tests/**\/*.test.mjs` under the current package with Node's own test runner.
 *
 * This exists for one reason: `node --test "tests/**\/*.test.mjs"` only expands the glob itself
 * from Node 21 onwards. On Node 20 — which this project supports — the quoted pattern is taken as
 * a literal file name, nothing matches, and the run fails. Listing the files here gives every
 * supported Node the same command, and keeps a shell's own globbing out of it on Windows.
 */

import { spawnSync } from 'node:child_process';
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

const result = spawnSync(process.execPath, ['--test', ...files], { stdio: 'inherit' });
process.exit(result.status ?? 1);
