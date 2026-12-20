'use strict';

function openModal(dialog, source) {
  const top = window.scrollY;
  dialog.addEventListener('close', () => {
    if (dialog.dataset.navigating) {
      delete dialog.dataset.navigating;
      return;
    }
    if (document.activeElement !== source && document.activeElement !== document.body) return;
    source.focus({preventScroll:true});
    window.scrollTo(0, top);
  }, {once:true});
  dialog.showModal();
}
for (const dialog of document.querySelectorAll('dialog')) {
  dialog.querySelector('.dismiss').addEventListener('click', () => dialog.close());
  dialog.addEventListener('click', event => {
    if (event.target === dialog) {
      const rect = dialog.getBoundingClientRect();
      if (event.clientX < rect.left || event.clientX > rect.right ||
          event.clientY < rect.top || event.clientY > rect.bottom) dialog.close();
    }
    const link = event.target.closest('a[href]');
    if (!link || event.ctrlKey || event.metaKey || event.shiftKey) return;
    dialog.dataset.navigating = 'true';
    dialog.close();
    // When the fragment hasn't changed, still return focus to the requested section.
    if (link.pathname === location.pathname && link.hash) {
      const target = document.getElementById(link.hash.slice(1));
      target?.focus({preventScroll:true});
      target?.scrollIntoView();
    }
  });
}
// Share image handling between the illustrated manual and product gallery.
function setupViewer() {
  const $ = selector => document.querySelector(selector);
  const viewer = $('.viewer');
  const canvas = $('.canvas');
  const photo = $('.canvas img');
  let zoom = 0;
  function fitSize() {
    return Math.min(1,canvas.clientWidth / photo.naturalWidth,canvas.clientHeight / photo.naturalHeight);
  }
  function setZoom(value) {
    if (!viewer.open || !photo.naturalWidth) return;
    const x = (canvas.scrollLeft + canvas.clientWidth / 2) / Math.max(canvas.clientWidth,photo.clientWidth);
    const y = (canvas.scrollTop + canvas.clientHeight / 2) / Math.max(canvas.clientHeight,photo.clientHeight);
    zoom = value === 0 ? 0 : Math.min(5,Math.max(fitSize(),value));
    photo.style.width = Math.round((zoom || fitSize()) * photo.naturalWidth) + 'px';
    canvas.scrollLeft = x * photo.clientWidth - canvas.clientWidth / 2;
    canvas.scrollTop = y * photo.clientHeight - canvas.clientHeight / 2;
  }
  function changeZoom(factor) { setZoom((zoom || fitSize()) * factor); }
  $('#larger').onclick = () => changeZoom(1.4);
  $('#smaller').onclick = () => changeZoom(1/1.4);
  $('#fit').onclick = () => setZoom(0);
  $('#actual').onclick = () => setZoom(1);
  photo.onload = () => setZoom(zoom);
  window.addEventListener('resize', () => setZoom(zoom));
  for (const shot of document.querySelectorAll('.shot')) {
    shot.addEventListener('click', event => {
      if (event.metaKey || event.ctrlKey || event.shiftKey) return;
      event.preventDefault();
      const image = shot.querySelector('img');
      $('#caption').textContent = photo.alt = image.alt;
      zoom = 0;
      photo.src = image.src;
      openModal(viewer, shot);
      setZoom(0);
    });
    shot.addEventListener('keydown', event => {
      if (event.key === ' ') { event.preventDefault(); shot.click(); }
    });
  }
  viewer.addEventListener('keydown', event => {
    if (event.ctrlKey || event.metaKey) return;
    const action = {
      '+': () => changeZoom(1.4), '=': () => changeZoom(1.4), '-': () => changeZoom(1/1.4),
      f: () => setZoom(0), '0': () => setZoom(1),
      ArrowLeft: () => canvas.scrollBy(-80,0), ArrowRight: () => canvas.scrollBy(80,0),
      ArrowUp: () => canvas.scrollBy(0,-80), ArrowDown: () => canvas.scrollBy(0,80)
    }[event.key];
    if (typeof action === 'function') { event.preventDefault(); action(); }
  });
}
if (document.querySelector('.viewer')) setupViewer();
