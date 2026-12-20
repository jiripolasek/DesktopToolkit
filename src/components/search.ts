import { groups, guideLink } from './catalog';
import { samples } from './gallery';
import toolkit from '../assets/toolkit-icon.png';

interface SearchPage {
  url: string;
  meta: { title: string };
  sub_results: { title: string; url: string }[];
}

interface Hit {
  data(): Promise<SearchPage>;
}

const base = import.meta.env.BASE_URL.replace(/\/$/, '');
const icons = import.meta.glob<string>('../assets/gallery-icons/*.svg', {
  eager: true, query: '?url&no-inline', import: 'default',
});
const controls = groups.flatMap(group => group.items);
const guideIcons = new Map(controls.map(item => [item.guide, item.icon]));
guideIcons.set('charts', 'LineChart');
guideIcons.set('markdown', 'MarkdownEditor');
guideIcons.set('styles', 'PillSearchBox');
guideIcons.set('property-editing', 'PropertyGrid');

function searchKey(name: string) {
  return name.toLowerCase().replace(/\s+/g, '');
}

export function initSearch(root: HTMLElement) {
  const input = root.querySelector('input')!;
  const toggle = root.querySelector<HTMLButtonElement>('.toggle')!;
  const field = root.querySelector<HTMLElement>('.field')!;
  const panel = root.querySelector<HTMLElement>('.panel')!;
  const list = root.querySelector<HTMLElement>('[role=listbox]')!;
  const message = root.querySelector<HTMLElement>('.message')!;
  const status = root.querySelector<HTMLElement>('[role=status]')!;
  const more = root.querySelector<HTMLButtonElement>('.more')!;
  const titles: Record<string, string> = JSON.parse(root.dataset.guides!);
  const guides = Object.entries(titles).map(([guide, name]) => ({ guide, name, icon: guideIcons.get(guide) }));
  const suggestions = [...controls, ...guides, ...samples].map(item => ({
    ...item, url: guideLink(item), key: searchKey(item.name),
  }));
  const links = new Set<string>();
  const labels = new Set<string>();
  let pending: Hit[] = [];
  let generation = 0;
  let timer: number;
  let current = -1;
  let submit = false;

  if (/Mac|iPhone|iPad|iPod/.test(navigator.platform)) {
    root.querySelector('kbd')!.textContent = '\u2318 K';
    input.setAttribute('aria-keyshortcuts', 'Meta+K');
  }

  function select(index: number) {
    list.children[current]?.setAttribute('aria-selected', 'false');
    current = index;
    const item = list.children[index];
    if (item) {
      item.setAttribute('aria-selected', 'true');
      input.setAttribute('aria-activedescendant', item.id);
      item.scrollIntoView({ block: 'nearest' });
    } else {
      input.removeAttribute('aria-activedescendant');
    }
  }

  function reset() {
    generation++;
    clearTimeout(timer);
    select(-1);
    submit = false;
    pending = [];
    links.clear();
    labels.clear();
    list.replaceChildren();
    panel.hidden = more.hidden = message.hidden = true;
    input.setAttribute('aria-expanded', 'false');
    status.textContent = '';
  }

  function close(restoreFocus = false) {
    reset();
    input.value = '';
    root.removeAttribute('data-open');
    if (restoreFocus) {
      if (toggle.offsetWidth) toggle.focus();
      else input.focus();
    }
  }

  function open() {
    root.setAttribute('data-open', '');
    input.focus();
    input.select();
  }

  function add(url: string, title: string, kind: string, icon?: string) {
    const labelKey = url.split('#')[0] + '#' + searchKey(title);
    if (links.has(url) || labels.has(labelKey)) return;
    const link = document.createElement('a');
    link.href = url;
    link.id = 'suggestion-' + links.size;
    link.tabIndex = -1;
    link.setAttribute('role', 'option');
    link.setAttribute('aria-selected', 'false');
    const image = document.createElement('img');
    image.alt = '';
    image.src = icons['../assets/gallery-icons/' + icon + '.svg'] ?? toolkit.src;
    const name = document.createElement('span');
    name.textContent = title;
    const label = document.createElement('small');
    label.textContent = kind;
    link.append(image, name, label);
    list.append(link);
    links.add(url);
    labels.add(labelKey);
  }

  function update(note = '') {
    panel.hidden = !links.size && !note;
    input.setAttribute('aria-expanded', String(!panel.hidden));
    message.textContent = note;
    message.hidden = !note;
    more.hidden = !pending.length;
    status.textContent = note || links.size + ' results shown';
    if (submit && links.size) (list.firstElementChild as HTMLAnchorElement).click();
  }

  async function loadMore() {
    const version = generation;
    const first = links.size;
    const fromButton = document.activeElement === more;
    if (fromButton) input.focus();
    more.hidden = true;
    try {
      const pages = await Promise.all(pending.slice(0, 10).map(hit => hit.data()));
      if (version !== generation) return;
      pending = pending.slice(10);
      for (const page of pages) {
        const [area, slug] = page.url.slice(base.length + 1).split('/');
        const kind = area === 'api' ? 'API' : 'Guide';
        const icon = guideIcons.get(slug);
        const firstMatch = page.sub_results[0];
        const section = firstMatch && !firstMatch.url.endsWith('#_top') && firstMatch.title !== page.meta.title;
        if (section) add(firstMatch.url, page.meta.title + ' / ' + firstMatch.title, kind, icon);
        else add(page.url, page.meta.title, kind, icon);
      }
      update(links.size ? '' : 'No results found.');
      if (fromButton && links.size > first) {
        input.focus();
        select(first);
      }
    } catch {
      if (version === generation) update('Could not load more results. Try again.');
    }
  }

  async function search(query: string, version: number) {
    try {
      const path = base + '/pagefind/pagefind.js';
      const pagefind = await import(/* @vite-ignore */ path);
      const { results } = await pagefind.search(query);
      if (version !== generation) return;
      pending = results;
      await loadMore();
    } catch {
      if (version === generation) update('Search is unavailable. Try again later.');
    }
  }

  input.addEventListener('input', () => {
    reset();
    const query = input.value.trim().toLowerCase();
    if (!query) return;
    const key = searchKey(query);
    const matches = suggestions.filter(item => item.key.includes(key));
    matches.sort((a, b) => Number(b.key === key) - Number(a.key === key));
    for (const { url, name, icon } of matches) {
      add(url, name, 'Guide', icon);
    }
    if (import.meta.env.DEV) {
      update('Full-text search is available in the built site.');
      return;
    }
    update(links.size ? '' : 'Searching...');
    timer = window.setTimeout(search, 120, query, generation);
  });

  input.addEventListener('keydown', event => {
    if (event.isComposing || event.altKey || event.ctrlKey || event.metaKey) return;
    if (event.key === 'Enter' && input.value.trim()) {
      event.preventDefault();
      const chosen = list.children[Math.max(0, current)] as HTMLAnchorElement | undefined;
      if (chosen) chosen.click();
      else submit = true;
    } else if (links.size && (event.key === 'ArrowDown' || event.key === 'ArrowUp')) {
      event.preventDefault();
      const last = links.size - 1;
      if (event.key === 'ArrowDown') select(current === last ? 0 : current + 1);
      else select(current <= 0 ? last : current - 1);
    }
  });

  toggle.addEventListener('click', open);
  root.querySelector('.dismiss')!.addEventListener('click', () => close(true));
  field.addEventListener('click', event => {
    if (event.target === field) input.focus();
  });
  more.addEventListener('click', loadMore);
  list.addEventListener('mousedown', event => event.preventDefault());
  list.addEventListener('click', event => {
    if ((event.target as Element).closest('a')) close();
  });
  root.addEventListener('keydown', event => {
    if (event.key === 'Escape' && !event.isComposing) {
      event.preventDefault();
      close(true);
    }
  });
  root.addEventListener('focusout', event => {
    if (root.contains(event.relatedTarget as Node | null)) return;
    window.setTimeout(() => {
      if (!root.contains(document.activeElement)) close();
    }, 0);
  });
  document.addEventListener('pointerdown', event => {
    if (root.hasAttribute('data-open') || !panel.hidden) {
      if (!root.contains(event.target as Node)) close();
    }
  });
  window.addEventListener('keydown', event => {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k' && !document.querySelector('dialog[open]')) {
      event.preventDefault();
      open();
    }
  });
}
