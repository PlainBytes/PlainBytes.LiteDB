// Checks commit messages, pull request titles, branch names and release labels
// against the PlainBytes git conventions. Node built-ins only.
//
//   node check-conventions.mjs --message <file>     commit-msg hook
//   node check-conventions.mjs --title <text>       pull request title
//   node check-conventions.mjs --branch <name>      branch name
//   node check-conventions.mjs --labels <a,b,...>   pull request labels
//   node check-conventions.mjs --author <login>     skip every check for a bot
//
// In CI, pass event data through env: CONVENTIONS_TITLE, CONVENTIONS_BRANCH,
// CONVENTIONS_LABELS and CONVENTIONS_AUTHOR stand in for the flags.

import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

export const RELEASE_LABELS = ['breaking', 'feature', 'fix', 'docs', 'dependencies', 'skip-changelog'];
export const BRANCH_KINDS = ['feature', 'bug'];
const MAX_SUBJECT = 72;
const MAX_BRANCH = 60;
const EMOJI = /\p{Extended_Pictographic}/u;
const PREFIX = /^[\w-]+(\([^)]*\))?!?:\s/;
const TAG = /^\[[^\]]*\]/;
const PAST_TENSE = /^\p{Lu}\p{Ll}+ed\b/u;
const PAST_OK = new Set(['Embed', 'Feed', 'Seed', 'Shed', 'Speed', 'Need', 'Proceed', 'Exceed', 'Succeed']);
const VAGUE = /^(wip|update|updates|fix|fixes|changes|stuff|misc|tmp|temp|test)\.?$/i;

export function isBot(login) {
  return typeof login === 'string' && login.endsWith('[bot]');
}

/** Problems with a commit subject or pull request title. */
export function checkSubject(subject) {
  const s = subject.trim();
  const p = [];
  if (!s) return ['the subject is empty'];
  if (PREFIX.test(s)) p.push('drop the type prefix, such as "feat:" or "fix(scope):"');
  if (TAG.test(s)) p.push('drop the bracketed tag, such as "[WIP]"');
  if (EMOJI.test(s)) p.push('remove the emoji');
  if (s.length > MAX_SUBJECT) p.push(`keep it to ${MAX_SUBJECT} characters (it has ${s.length})`);
  if (/[.!]$/.test(s)) p.push('end without a full stop or exclamation mark');
  if (/^\p{Ll}/u.test(s) && !/^[a-z]+[A-Z]/.test(s)) p.push('start with a capital letter (sentence case)');
  const first = s.split(/\s/)[0];
  if (PAST_TENSE.test(first) && !PAST_OK.has(first)) p.push(`use the imperative ("${first.replace(/ed$/, '')}", not "${first}")`);
  if (VAGUE.test(s)) p.push('say what changed');
  return p;
}

/** Problems with a full commit message, as git writes it to the commit-msg file. */
export function checkMessage(text) {
  const lines = text.split('\n').filter((l) => !l.startsWith('#'));
  while (lines.length && !lines[lines.length - 1].trim()) lines.pop();
  const subject = lines[0] ?? '';
  if (/^(Merge|Revert) /.test(subject) || /^(fixup|squash|amend)! /.test(subject)) return [];
  const p = checkSubject(subject);
  if (lines.length > 1 && lines[1].trim()) p.push('leave a blank line after the subject');
  return p;
}

/** Problems with a branch name. */
export function checkBranch(name) {
  if (name.startsWith('dependabot/') || name === 'main') return [];
  const p = [];
  const [kind, ...rest] = name.split('/');
  const summary = rest.join('/');
  if (!BRANCH_KINDS.includes(kind) || !summary) p.push(`start with ${BRANCH_KINDS.map((k) => `"${k}/"`).join(' or ')}`);
  else if (!/^(\d+-)?[a-z0-9]+(-[a-z0-9]+)*$/.test(summary)) p.push('after the slash, use "<issue>-<short-kebab-summary>" in lowercase a-z, 0-9 and hyphens');
  if (name.length > MAX_BRANCH) p.push(`keep it to ${MAX_BRANCH} characters (it has ${name.length})`);
  if (/(^|[-/])wip($|-)/.test(name)) p.push('say what the branch is for instead of "wip"');
  return p;
}

/** Problems with a pull request's labels. */
export function checkLabels(labels) {
  const release = labels.filter((l) => RELEASE_LABELS.includes(l));
  if (release.length === 1) return [];
  const list = RELEASE_LABELS.join(', ');
  return release.length === 0
    ? [`add one release label: ${list}`]
    : [`use exactly one release label, not ${release.join(' and ')}`];
}

function parseArgs(argv) {
  const opts = {
    title: process.env.CONVENTIONS_TITLE,
    branch: process.env.CONVENTIONS_BRANCH,
    labels: process.env.CONVENTIONS_LABELS,
    author: process.env.CONVENTIONS_AUTHOR,
    message: undefined,
  };
  for (let i = 0; i < argv.length; i += 2) {
    const key = argv[i].replace(/^--/, '');
    if (!(key in opts) || argv[i + 1] === undefined) throw new Error(`unknown or incomplete option ${argv[i]}`);
    opts[key] = argv[i + 1];
  }
  return opts;
}

export function run(argv) {
  const o = parseArgs(argv);
  if (isBot(o.author)) return [];
  const out = [];
  const add = (what, problems) => { for (const p of problems) out.push(`${what}: ${p}`); };
  if (o.message !== undefined) add('Commit message', checkMessage(readFileSync(o.message, 'utf8')));
  if (o.title !== undefined) add(`Pull request title "${o.title}"`, checkSubject(o.title));
  if (o.branch !== undefined) add(`Branch "${o.branch}"`, checkBranch(o.branch));
  if (o.labels !== undefined) add('Labels', checkLabels(o.labels.split(',').map((l) => l.trim()).filter(Boolean)));
  return out;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  try {
    const problems = run(process.argv.slice(2));
    for (const p of problems) console.error(p);
    if (problems.length) {
      console.error('See the PlainBytes git conventions.');
      process.exit(1);
    }
  } catch (e) {
    console.error(e.message);
    process.exit(2);
  }
}
