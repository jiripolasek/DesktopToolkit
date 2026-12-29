import { execFileSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, readFileSync, readdirSync, unlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { packagesUrl, repositoryUrl } from '../site-links.mjs';
import { syncApiReference } from './sync-api-reference.mjs';

const site = fileURLToPath(new URL('../', import.meta.url));

function libraryWorktree() {
  const output = execFileSync('git', ['worktree', 'list', '--porcelain', '-z'], { cwd: site, encoding: 'utf8' });
  const entries = output.split('\0\0').map(entry => entry.split('\0'));
  const source = entries.find(fields => fields.includes('branch refs/heads/main')) ?? entries[0];
  const directory = source[0].slice('worktree '.length);
  if (directory && existsSync(path.join(directory, 'eng/Get-Components.ps1'))) return directory;
  throw new Error('Set COMPONENTS_ROOT to a checkout of the library branch.');
}

const root = path.resolve(process.env.COMPONENTS_ROOT || libraryWorktree());
console.log('Reading component guides from ' + root);
const icons = path.join(site, 'src/assets/gallery-icons');
mkdirSync(icons, { recursive: true });
for (const source of ['gallery/app/Assets/Icons', 'components/Charts/dev/Assets/Icons']) {
  for (const name of readdirSync(path.join(root, source))) {
    if (!name.endsWith('.svg') || name === 'Gallery.svg') continue;
    copyFileSync(path.join(root, source, name), path.join(icons, name));
  }
}

const catalog = JSON.parse(execFileSync(
  'pwsh', ['-NoProfile', '-File', path.join(root, 'eng/Get-Components.ps1'), '-Json'],
  { encoding: 'utf8' },
));
const apiComponents = syncApiReference(site, catalog);
const templates = path.join(site, 'public/localization-templates');
mkdirSync(templates, { recursive: true });
const catalogFile = /^JPSoftworks\.DesktopToolkit\.[\w.]+\.resw$/;
const expectedTemplates = new Set();
const output = path.join(site, 'src/content/docs/components');
const quickStarts = path.join(site, 'src/content/quick-starts');
const localPreviewInstall = readFileSync(path.join(quickStarts, 'local-preview-install.md'), 'utf8').trim();
const guideRoutes = new Map(catalog.map(({ project, slug }) => [
  path.posix.join(path.posix.dirname(project), 'README.md'), '../' + slug + '/',
]));
mkdirSync(output, { recursive: true });
const expectedFiles = new Set();
for (const item of catalog) {
  const filename = item.slug + '.md';
  const directory = path.posix.dirname(item.project);
  const strings = path.join(root, directory, 'Strings/en-US');
  if (existsSync(strings)) {
    for (const name of readdirSync(strings).filter(name => catalogFile.test(name))) {
      copyFileSync(path.join(strings, name), path.join(templates, name));
      expectedTemplates.add(name);
    }
  }
  const readme = readFileSync(path.join(root, directory, 'README.md'), 'utf8');
  const licenseUrl = repositoryUrl + '/blob/main/' + path.posix.join(directory, '../LICENSE');
  const guide = readme
    .replace(/^# [^\r\n]+\r?\n/, '')
    .trim()
    .replaceAll('](../LICENSE)', '](' + licenseUrl + ')')
    .replace(/\]\((?!\/)([^#:\s()]+)(#[^\s()]*)?\)/g, (link, target, fragment = '') => {
      const file = path.posix.join(directory, target);
      if (file.startsWith('../') || !existsSync(path.join(root, file))) return link;
      const href = guideRoutes.get(file) ?? repositoryUrl + '/blob/main/' + file;
      return '](' + href + fragment + ')';
    });
  const quickStartPath = path.join(quickStarts, filename);
  const quickStart = existsSync(quickStartPath)
    ? readFileSync(quickStartPath, 'utf8')
        .trim()
        .replace('{{installLocalPreview}}', localPreviewInstall)
        .replaceAll('{{packageId}}', item.packageId)
        .replaceAll('{{version}}', item.version)
    : '';
  const page = [
    '---', 'title: ' + JSON.stringify(item.title), 'description: ' + JSON.stringify(item.description), '---', '',
    '**Package** `' + item.packageId + '`  ', '**Source version** `' + item.version + '` (' + item.stage + ')', '',
    ...(apiComponents.has(item.slug) ? ['[API reference](../../api/' + item.slug + '/)', ''] : []),
    ...(quickStart ? [quickStart, '', '## Reference', ''] : []),
    guide,
    '',
  ].join('\n');
  writeFileSync(path.join(output, filename), page.replace(/\r\n/g, '\n'));
  expectedFiles.add(filename);
}
for (const name of readdirSync(templates)) {
  if (catalogFile.test(name) && !expectedTemplates.has(name)) unlinkSync(path.join(templates, name));
}
for (const filename of readdirSync(output)) {
  if (/^[a-z0-9-]+\.md$/.test(filename) && !expectedFiles.has(filename)) unlinkSync(path.join(output, filename));
}
const packageIndex = [
  '---',
  'title: Packages',
  'description: Package IDs, versions, and guides for JPSoftworks Desktop Toolkit.',
  '---',
  '',
  'Browse [published packages on NuGet](' + packagesUrl + '), including prereleases. The versions below come from the source checkout and may be newer.',
  '',
];
for (const item of catalog) {
  packageIndex.push(
    '## [' + item.title + '](../components/' + item.slug + '/)',
    '',
    item.description.replaceAll('WinUI 3', 'WinUI&nbsp;3'),
    '',
    '**Package ID** `' + item.packageId + '`  ',
    '**Version** `' + item.version + '` (' + item.stage + ')',
    '',
  );
}
writeFileSync(path.join(output, '../packages.md'), packageIndex.join('\n'));
console.log('Generated the package index and ' + expectedFiles.size + ' component guide(s).');
