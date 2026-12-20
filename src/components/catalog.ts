import catalog from '../content/docs/catalog.md?raw';

// Each catalog list item starts with its Gallery icon and primary guide link.
const entry = /^- !\[\]\(.+?\/([\w-]+)\.svg\) \[([^\]]+)\]\(\.\.\/components\/([\w-]+)\/(?:#([\w-]+))?\)/;

export const groups = catalog.split(/^## /m).slice(1).map(section => {
  const [title, ...lines] = section.split(/\r?\n/);
  const items = lines.filter(line => line.startsWith('- ')).map(line => {
    const match = line.match(entry);
    if (!match) throw new Error('Expected a catalog icon and guide link in ' + line);
    const [, icon, name, guide, anchor] = match;
    return { name, icon, guide, anchor };
  });
  return { title, items };
});

export function guideLink({ guide, anchor }: { guide: string; anchor?: string }) {
  const base = import.meta.env.BASE_URL.replace(/\/$/, '');
  return base + '/components/' + guide + '/' + (anchor ? '#' + anchor : '');
}
