const by = id => document.getElementById(id)
const tiles = Array.from(document.querySelectorAll('.thumb'))
const dialog = document.querySelector('dialog')
const picker = document.querySelector('select')
let index = 0

// Show the shipping edition's language, separately from the preview gallery.
const available = by('available')
const locale = document.documentElement.lang
if (Intl.DisplayNames?.supportedLocalesOf([locale]).length) {
  available.textContent = new Intl.DisplayNames(locale, {type: 'language'}).of(available.dataset.locale)
}

function show(i) {
  index = (i + tiles.length) % tiles.length
  const tile = tiles[index]
  tiles.forEach((t, n) => t.setAttribute('aria-pressed', n === index))
  const caption = tile.getAttribute('aria-label')
  document.querySelector('figcaption span').textContent = caption
  by('counter').textContent = [index + 1, tiles.length].map(n => String(n).padStart(2, '0')).join(' / ')
  for (const img of [by('shot'), by('full')]) {
    img.src = tile.querySelector('img').src
    img.alt = caption
  }
}

function reveal() {
  const panel = by(location.hash.slice(1))
  if (panel?.tagName === 'DETAILS') {
    panel.open = true
    panel.scrollIntoView()
  }
}

picker.onchange = () => { location.href = picker.value + location.hash }
tiles.forEach((tile, i) => { tile.onclick = () => show(i) })
by('prev').onclick = () => show(index - 1)
by('next').onclick = () => show(index + 1)
by('enlarge').onclick = () => dialog.showModal()
by('close').onclick = () => dialog.close()
dialog.onclick = e => { if (e.target === dialog) dialog.close() }
document.addEventListener('keydown', e => {
  if (e.target === picker || e.altKey || e.ctrlKey || e.metaKey) return
  const step = document.dir === 'rtl' ? -1 : 1
  if (e.key === 'ArrowRight') show(index + step)
  if (e.key === 'ArrowLeft') show(index - step)
})
window.addEventListener('hashchange', reveal)
show(0)
reveal()
