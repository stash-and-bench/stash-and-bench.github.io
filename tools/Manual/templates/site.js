'use strict';

document.documentElement.classList.add('interactive');
const toggle = document.querySelector('.toggle');
const nav = document.querySelector('#nav');

function showMenu(open) {
  toggle.setAttribute('aria-expanded', String(open));
  toggle.querySelector('use').setAttribute('href', open ? '#close' : '#menu');
}
toggle.addEventListener('click', () => showMenu(toggle.getAttribute('aria-expanded') !== 'true'));
document.addEventListener('keydown', event => {
  if (event.key === 'Escape' && toggle.getAttribute('aria-expanded') === 'true') {
    showMenu(false);
    toggle.focus();
  }
});
for (const name of ['click', 'focusin']) {
  document.addEventListener(name, event => {
    if (!event.target.closest('.bar') || event.target.closest('#nav a') && name === 'click') showMenu(false);
  });
}
matchMedia('(max-width: 960px)').addEventListener('change', () => showMenu(false));

function updateNavigation() {
  for (const link of nav.querySelectorAll('a')) {
    const normalize = path => path.replace(/index\.html$/, '');
    if (normalize(link.pathname) === normalize(location.pathname) && link.hash === location.hash) {
      link.setAttribute('aria-current', link.hash ? 'location' : 'page');
    } else if (document.body.classList.contains('guide') && link.pathname.endsWith('/guides/index.html')) {
      link.setAttribute('aria-current', 'location');
    } else link.removeAttribute('aria-current');
  }
}
window.addEventListener('hashchange', updateNavigation);
updateNavigation();

for (const widget of document.querySelectorAll('[data-switch]')) {
  const shots = [...widget.querySelectorAll('.shot')];
  const choices = [...widget.querySelectorAll('.choices button')];
  const description = widget.querySelector('.caption p');
  let active = 0;

  function select(index) {
    active = (index + shots.length) % shots.length;
    shots.forEach((shot, i) => {
      shot.hidden = i !== active;
      choices[i].setAttribute('aria-pressed', String(i === active));
    });
    if (description) description.textContent = choices[active].dataset.detail;
  }
  choices.forEach((button, i) => {
    button.addEventListener('click', () => select(i));
    button.addEventListener('keydown', event => {
      const target = { ArrowRight:i+1, ArrowLeft:i-1, ArrowDown:i+1, ArrowUp:i-1, Home:0, End:shots.length-1 }[event.key];
      if (typeof target !== 'number' || event.altKey || event.ctrlKey || event.metaKey) return;
      event.preventDefault();
      select(target);
      choices[active].focus();
    });
  });
  widget.querySelectorAll('.caption button').forEach((button, i) => {
    button.addEventListener('click', () => select(active + (i ? 1 : -1)));
  });
}
