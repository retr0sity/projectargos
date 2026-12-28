// Finds mistakes in the Unity project without opening Unity. Run with: node --test ci/project.test.js
// A test marked "todo" describes a known bug: it is reported, but does not fail the run.
const { test } = require('node:test'), assert = require('node:assert/strict');
const fs = require('fs'), path = require('path'), { execFileSync } = require('child_process');
const root = path.join(__dirname, '..');
const files = execFileSync('git', ['-C', root, '-c', `safe.directory=${root.replaceAll('\\', '/')}`, 'ls-files', '-z', 'Assets', 'ProjectSettings'], { encoding: 'utf8', maxBuffer: 1e8 }).split('\0').filter(Boolean);
const names = new Set(files), read = (file) => fs.readFileSync(path.join(root, file), 'utf8');
const scripts = files.filter((f) => f.startsWith('Assets/ProgrammingTeamAssets/') && f.endsWith('.cs'));
// Unity skips names that start with a dot or end with ~
const assets = files.filter((f) => f.startsWith('Assets/') && !/(^|\/)\.|~(\/|$)/.test(f));

test('every asset has its .meta file, and every .meta file its asset', () => {
  const folders = new Set();
  for (const file of assets) for (let dir = path.posix.dirname(file); dir !== 'Assets'; dir = path.posix.dirname(dir)) folders.add(dir);
  const alone = assets.filter((f) => !f.endsWith('.meta') && !names.has(`${f}.meta`));
  const left = assets.filter((f) => f.endsWith('.meta') && !names.has(f.slice(0, -5)) && !folders.has(f.slice(0, -5)) && !/^folderAsset: yes/m.test(read(f)));
  assert.deepEqual({ alone, left }, { alone: [], left: [] });
});

test('no two assets have the same id', () => {
  const seen = new Map(), double = [];
  for (const file of assets.filter((f) => f.endsWith('.meta'))) {
    const id = read(file).match(/^guid: (\w+)/m)?.[1];
    if (seen.has(id)) double.push([seen.get(id), file]);
    seen.set(id, file);
  }
  assert.deepEqual(double, []);
});

test('every scene in the build exists', () => {
  const scenes = [...read('ProjectSettings/EditorBuildSettings.asset').matchAll(/enabled: 1\s+path: (.+)/g)].map((m) => m[1].trim());
  assert.ok(scenes.length > 0);
  assert.deepEqual(scenes.filter((s) => !names.has(s)), []);
});

const users = (pattern, except) => scripts.filter((f) => !f.endsWith(except) && pattern.test(read(f).replace(/\/\/.*/g, ''))).map((f) => path.basename(f));

test('only the cart itself changes its list', { todo: 'CashierInteractable removes an item without lowering the total, so the player still pays for it' }, () =>
  assert.deepEqual(users(/CartManager\.Instance\.items\.(Remove|Add|Clear|Insert)/, 'CartManager.cs'), []));

test('a new game starts the quests again', { todo: 'nothing calls ResetQuest' }, () => assert.notDeepEqual(users(/\.ResetQuest\(/, 'QuestManager.cs'), []));
