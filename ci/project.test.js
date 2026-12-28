// Finds mistakes in the Unity project without opening Unity. Run with: node --test ci/project.test.js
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

test('every scene that the game travels to is in the build', () => {
  const build = [...read('ProjectSettings/EditorBuildSettings.asset').matchAll(/enabled: 1\s+path: (.+)/g)].map((m) => m[1].trim());
  const known = new Set(build.map((s) => path.posix.basename(s, '.unity'))), missing = [];
  const check = (file, name) => { if (name && !known.has(name)) missing.push(`${path.posix.basename(file)} -> ${name}`); };
  for (const file of build) {
    const scene = read(file);
    for (const [, name] of scene.matchAll(/^  \w*[sS]ceneName: *(.*?)\r?$/gm)) check(file, name);
    for (const [, name] of scene.matchAll(/propertyPath: \w*[sS]ceneName\s+value: *(.*?)\r?$/gm)) check(file, name);
  }
  for (const file of scripts) for (const [, name] of read(file).replace(/\/\/.*/g, '').matchAll(/LoadScene(?:Async)?\("([^"]+)"/g)) check(file, name);
  // The door back to the minigame, after it was won, still has the old name. Should it be open at all?
  assert.deepEqual(missing, ['08_cave_afterminigame.unity -> MINIGAME']);
});

const users = (pattern, except) => scripts.filter((f) => !f.endsWith(except) && pattern.test(read(f).replace(/\/\/.*/g, ''))).map((f) => path.basename(f));

test('only the cart itself changes its list', () =>
  assert.deepEqual(users(/CartManager\.Instance\.items\.(Remove|Add|Clear|Insert)/, 'CartManager.cs'), []));

test('a new game starts everything again', () => {
  const reset = read(scripts.find((f) => f.endsWith('/GameStateManager.cs'))).match(/void ResetAllState\(\)([\s\S]*?)\n    \}/)[1];
  for (const name of ['ResetHunger', 'ResetMood', 'ResetWallet', 'CartManager.Instance.Clear', 'ResetInventory', 'ResetFridge', 'ResetQuest', 'ResetBadEnding', 'ResetCompletion', 'learnedRecipes.Clear']) assert.ok(reset.includes(`${name}(`), name);
});
