interface Screenshot {
  link: HTMLAnchorElement;
  title: string;
  alt: string;
}

export function bindViewer(dialog: HTMLDialogElement, current: () => Screenshot, step: (delta: number) => void) {
  const title = dialog.querySelector('strong')!;
  const zoom = dialog.querySelector<HTMLButtonElement>('.zoom')!;
  const photo = dialog.querySelector('img')!;

  function display() {
    const slide = current();
    title.textContent = slide.title;
    zoom.setAttribute('aria-pressed', 'false');
    photo.src = slide.link.href;
    photo.alt = slide.alt;
  }

  function move(delta: number) {
    step(delta);
    display();
  }

  zoom.addEventListener('click', event => {
    const bounds = photo.getBoundingClientRect();
    const x = event.detail ? (event.clientX - bounds.left) / bounds.width : 0.5;
    const y = event.detail ? (event.clientY - bounds.top) / bounds.height : 0.5;
    const expand = zoom.getAttribute('aria-pressed') === 'false';
    zoom.setAttribute('aria-pressed', String(expand));
    const viewport = zoom.parentElement!;
    viewport.scrollLeft = x * photo.width - viewport.clientWidth / 2;
    viewport.scrollTop = y * photo.height - viewport.clientHeight / 2;
  });

  for (const button of dialog.querySelectorAll<HTMLButtonElement>('[data-step]')) {
    button.addEventListener('click', () => move(Number(button.dataset.step)));
  }
  dialog.addEventListener('keydown', event => {
    if (event.key === 'ArrowLeft') move(-1);
    if (event.key === 'ArrowRight') move(1);
  });
  dialog.addEventListener('click', event => {
    if (event.target === dialog) dialog.close();
  });
  dialog.addEventListener('close', () => current().link.focus({ preventScroll: true }));

  return (event: MouseEvent) => {
    if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    display();
    dialog.showModal();
  };
}
