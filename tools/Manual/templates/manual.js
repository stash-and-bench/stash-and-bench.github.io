'use strict';
const $ = selector => document.querySelector(selector);

// Keep a single chapter list in the document, including when it becomes a drawer.
const chapters = $('#chapters');
const drawer = $('.drawer');
const menu = $('.hamburger');
const mobile = matchMedia('(max-width: 900px)');
const search = $('.search');
const query = $('#query');
const results = $('#results');

menu.addEventListener('click', () => {
  drawer.append(chapters);
  menu.setAttribute('aria-expanded', 'true');
  openModal(drawer, menu);
  drawer.scrollTop = 0;
});
drawer.addEventListener('close', () => {
  $('.workspace').prepend(chapters);
  menu.setAttribute('aria-expanded', 'false');
});
mobile.addEventListener('change', () => { if (drawer.open) drawer.close(); });
$('.print').addEventListener('click', () => window.print());

const entries = window.manualIndex;
const normalize = s => s.toLowerCase().replace(/[^\p{L}\p{N}]+/gu, ' ').trim();
const catalog = entries.map(entry => ({
  entry, title:normalize(entry.title), heading:normalize(entry.heading), body:normalize(entry.text)
}));

function matches(term) {
  if (!term) return entries.filter(e => e.title === e.heading && e.chapter);
  const words = [...new Set(term.split(' '))];
  const scored = [];
  for (const {entry, title, heading, body} of catalog) {
    if (!words.every(w => heading.includes(w) || body.includes(w) || title.includes(w))) continue;
    let score = heading === term ? 1000 : heading.includes(term) ? 500 : 0;
    if (body.includes(term)) score += 90;
    if (title === term) score += 40;
    for (const word of words) {
      if (heading.includes(word)) score += 35;
      if (body.includes(word)) score += 5;
      if (title.includes(word)) score += 3;
    }
    scored.push({entry, score});
  }
  return scored.sort((a,b) => b.score - a.score).map(result => result.entry);
}

function appendMatch(parent, text, term) {
  if (!term) { parent.textContent = text; return; }
  const pos = text.toLowerCase().indexOf(term);
  if (pos < 0) { parent.textContent = text; return; }
  const mark = document.createElement('mark');
  mark.textContent = text.slice(pos, pos + term.length);
  parent.append(text.slice(0, pos), mark, text.slice(pos + term.length));
}

let active = 0;
function select(index, scroll) {
  const links = results.querySelectorAll('a');
  if (!links.length) return;
  active = (index + links.length) % links.length;
  links.forEach((a,i) => {
    a.classList.toggle('selected',i === active);
    if (i === active) a.setAttribute('aria-current','true');
    else a.removeAttribute('aria-current');
  });
  if (scroll) $('.result-title').textContent =
    (active + 1) + ' of ' + links.length + ' · ' + links[active].querySelector('strong').textContent;
  if (scroll) links[active].scrollIntoView({block:'nearest'});
}
function refresh() {
  const term = normalize(query.value);
  const items = matches(term);
  $('.result-title').textContent = !term ? 'Browse chapters' :
    items.length === 1 ? '1 result' : items.length + ' results';
  results.replaceChildren();
  for (const item of items) {
    const link = document.createElement('a');
    link.href = item.url;
    const chapter = document.createElement('small');
    chapter.textContent = item.chapter ? 'Chapter ' + String(item.chapter).padStart(2,'0') : 'Overview';
    if (item.title !== item.heading) chapter.textContent += ' · ' + item.title;
    const heading = document.createElement('strong');
    appendMatch(heading,item.heading,term);
    link.append(chapter,heading);
    if (term && item.text) {
      const body = document.createElement('span');
      const text = item.text.toLowerCase();
      const match = [term,...term.split(' ')].find(word => text.includes(word));
      const start = match ? Math.max(0,text.indexOf(match) - 42) : 0;
      const snippet = (start ? '…' : '') + item.text.slice(start,start+155) +
        (item.text.length > start+155 ? '…' : '');
      appendMatch(body,snippet,match);
      link.append(body);
    }
    results.append(link);
  }
  if (!items.length) {
    const empty = document.createElement('p');
    empty.textContent = 'Try a shorter phrase, such as “restore” or “low stock”.';
    results.append(empty);
  }
  results.scrollTop = 0;
  select(0, false);
}
function openSearch(source) {
  query.value = '';
  refresh();
  openModal(search, source);
  query.focus();
}
$('.search-open').addEventListener('click', event => openSearch(event.currentTarget));
if (navigator.platform.includes('Mac')) $('.search-open kbd').textContent = '⌘ K';
query.addEventListener('input',refresh);
results.addEventListener('focusin', event => {
  const i = [...results.querySelectorAll('a')].indexOf(event.target);
  if (i >= 0) select(i,false);
});
search.addEventListener('keydown', event => {
  if (event.key === 'Escape') { event.preventDefault(); search.close(); return; }
  if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
    event.preventDefault();
    const links = [...results.querySelectorAll('a')];
    if (!links.length) return;
    const current = links.indexOf(document.activeElement);
    select((current < 0 ? active : current) + (event.key === 'ArrowDown' ? 1 : -1), true);
    if (current !== -1) links[active].focus({preventScroll:true});
  } else if (event.key === 'Enter' && event.target === query) {
    event.preventDefault();
    results.querySelector('.selected')?.click();
  }
});
document.addEventListener('keydown', event => {
  if ($('dialog[open]') || event.altKey || event.isComposing) return;
  if (((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === 'k') ||
      (event.key === '/' && !(event.metaKey || event.ctrlKey))) {
    event.preventDefault();
    openSearch(document.activeElement === document.body ? $('.search-open') : document.activeElement);
  }
});

const sections = [...document.querySelectorAll('article h2')];
const anchors = document.querySelectorAll('.toc nav a, .mobile-toc a');
function highlightSection() {
  const edge = $('.mast').offsetHeight + 58;
  const heading = sections.findLast(h => h.getBoundingClientRect().top <= edge) || sections[0];
  for (const a of anchors) {
    if (a.hash === '#' + heading?.id) a.setAttribute('aria-current','location');
    else a.removeAttribute('aria-current');
  }
}
window.addEventListener('scroll',highlightSection,{passive:true});
highlightSection();
