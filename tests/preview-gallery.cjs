// Playwright CLI run-code. Start on one of the local HTML previews and keep all requests local.
async page => {
  const origin = new URL(page.url()).origin
  if (!/^http:\/\/127\.0\.0\.1:\d+$/.test(origin)) throw Error('Expected the local u8Edit preview')
  await page.route('**/*', route =>
    route.request().url().startsWith(origin + '/') ? route.continue() : route.abort())
  const pages = await page.locator('select option').evaluateAll(options =>
    options.map(o => [o.lang, o.value]))
  if (new Set(pages.map(([lang]) => lang)).size !== 53) throw Error('Expected 53 locales')
  const problems = []
  page.on('pageerror', e => problems.push([page.url(), e.message]))
  for (const [lang, file] of pages) {
    if (file !== (lang === 'en-US' ? 'index.html' : lang + '.html')) throw Error('Unexpected page ' + file)
    await page.goto(origin + '/' + file)
    const rtl = ['ar', 'fa', 'pa-Arab', 'ur'].includes(lang)
    for (const width of [360, 768, 1366]) {
      await page.setViewportSize({width, height: 900})
      const errors = await page.evaluate(async ({lang, rtl}) => {
        await document.fonts.ready
        const errors = []
        const root = document.documentElement
        if (root.lang !== lang || root.dir !== (rtl ? 'rtl' : 'ltr')) errors.push('language or direction')
        const path = document.querySelector('.update bdi')
        if (!path.textContent.includes(rtl ? '←' : '→')) errors.push('menu path direction')
        if (root.scrollWidth > root.clientWidth + 1) errors.push('horizontal overflow')
        for (const e of document.querySelectorAll('h1,h2,figcaption,header,footer,.strip,.update,.store,figure')) {
          if (e.scrollWidth > e.clientWidth + 1 ||
              (e.scrollHeight > e.clientHeight + 1 && getComputedStyle(e).overflowY !== 'visible'))
            errors.push('clipped ' + (e.className || e.tagName))
        }
        for (const e of document.querySelectorAll('h1,h2')) {
          const next = e.nextElementSibling
          if (!next) continue
          const content = document.createRange()
          content.selectNodeContents(e)
          const a = content.getBoundingClientRect()
          const b = next.getBoundingClientRect()
          if (Math.min(a.right, b.right) - Math.max(a.left, b.left) > 1 &&
              Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top) > 1)
            errors.push('heading overlaps next block')
        }
        const by = id => document.getElementById(id)
        const buttons = [...document.querySelectorAll('.thumb')]
        if (buttons.length !== 6) errors.push('missing scenes')
        if ((by('next').getBoundingClientRect().left < by('prev').getBoundingClientRect().left) !== rtl)
          errors.push('arrow placement')
        if ((getComputedStyle(by('next')).transform !== 'none') !== rtl) errors.push('arrow direction')
        for (const [i, button] of buttons.entries()) {
          const image = button.querySelector('img')
          if (image.naturalWidth < 1366 || !image.src.includes('/media/' + lang + '/')) errors.push('image ' + i)
          const caption = button.getAttribute('aria-label')
          if (!caption || by('shot').alt !== caption || by('shot').src !== image.src ||
              document.querySelector('figcaption span').textContent !== caption ||
              button.getAttribute('aria-pressed') !== 'true') errors.push('scene ' + i)
          by('next').click()
        }
        return errors
      }, {lang, rtl})
      if (errors.length) problems.push([lang, width, ...errors])
      if ((lang === 'ar' && width === 360) || (lang === 'fi' && width === 768) || (lang === 'de' && width === 1366))
        await page.screenshot({path: 'output/playwright/phase7/' + lang + '-' + width + '.png', fullPage: true})
    }
    await page.keyboard.press(rtl ? 'ArrowLeft' : 'ArrowRight')
    if (await page.locator('.thumb').nth(1).getAttribute('aria-pressed') !== 'true') problems.push([lang, 'keyboard'])
    await page.locator('#enlarge').click()
    await page.locator('dialog[open]').waitFor()
    if (await page.locator('#full').getAttribute('alt') !== await page.locator('#shot').getAttribute('alt'))
      problems.push([lang, 'dialog caption'])
    await page.keyboard.press('Escape')
    await page.locator('dialog').waitFor({state:'hidden'})
  }
  if (problems.length) throw Error(JSON.stringify(problems))
  return {locales:pages.length, sizes:3, scenes:6}
}
