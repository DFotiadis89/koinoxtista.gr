// Run only in CI. Use the runner's installed browser and a synthetic GPT response.
import assert from 'node:assert/strict'
import { readFile, writeFile } from 'node:fs/promises'
import { spawn } from 'node:child_process'
import { createRequire } from 'node:module'
const { chromium } = createRequire(process.env.RUNNER_TEMP + '/ad-browser/package.json')('playwright-core')
assert.equal(process.env.GITHUB_ACTIONS, 'true')

const file = '../admin/src/content/advertising.json'
const original = await readFile(file, 'utf8')
const url = 'http://127.0.0.1:4391/guide/expenses/'
const production = await readFile('dist/index.html', 'utf8')
assert.doesNotMatch(production, /publisher-sample|securepubads|data-placement=/)
await assert.rejects(readFile('dist/guide/expenses/index.html'), {code:'ENOENT'})
const browser = await chromium.launch({channel: 'chrome', headless: true})
try {
  for (const [placement, googleSample] of [['off',true],['invalid',true],['inline',false],['footer',true],['inline',true],['sidebar',true]]) {
    await writeFile(file, JSON.stringify({placement, googleSample}))
    const child = spawn(process.execPath, ['preview-ads.mjs'], {stdio:['ignore','pipe','inherit']})
    try {
      await new Promise((ok, fail) => {
        const timer = setTimeout(() => fail(Error('Preview startup timeout')), 45000)
        child.stdout.on('data', chunk => {
          if (chunk.toString().includes(url)) { clearTimeout(timer); ok() }
        })
        child.once('exit', () => { clearTimeout(timer); fail(Error('Preview exited')) })
      })
      for (const width of [390,1440]) {
        const page = await browser.newPage({viewport:{width,height:900}})
        const remote = []
        await page.route('**/*', route => {
          const target = route.request().url()
          if (target.startsWith('http://127.0.0.1:4391/')) return route.continue()
          remote.push(target)
          if (target !== 'https://securepubads.g.doubleclick.net/tag/js/gpt.js') return route.abort()
          return route.fulfill({ contentType:'text/javascript',headers:{'Access-Control-Allow-Origin':'*'},body:`
            const calls = window.calls = []
            const slot = {addService() {}}
            let render
            const service = {addEventListener(_, cb) {render=cb}, refresh(slots) {
              calls.push(slots[0]===slot); render({slot,isEmpty:false})
            }}
            Object.assign(window.googletag,{
              defineSlot(path,size,id) {calls.push(path,size,id);return slot},
              pubads:()=>service, setConfig(o){calls.push(o.disableInitialLoad)},
              enableServices(){}, display(id){calls.push(id)}
            })
            window.googletag.cmd.forEach(callback=>callback())
          `})
        })
        await page.goto(url)
        const box = page.locator('[data-placement]')
        const on = ['inline','sidebar','footer'].includes(placement)
        assert.equal(await box.count(), on ? 1 : 0)
        assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth <= innerWidth), true)
        assert.deepEqual(remote,[])
        if (on) {
          const visible = width >= 1080 || placement !== 'sidebar'
          assert.equal(await box.isVisible(),visible)
          assert.equal(await box.getAttribute('data-placement'), placement)
          assert.equal(await box.locator('button').count(),googleSample ? 1 : 0)
          if (visible && googleSample) {
            await box.locator('button').click({timeout:4000})
            await page.waitForFunction(()=>window.calls?.length===6,null,{timeout:5000})
            const wide = placement==='footer' && width===1440
            assert.deepEqual(await page.evaluate(()=>window.calls),[
              wide?'/6355419/Travel/Europe':'/6355419/Travel/Europe/France/Paris',
              wide?[728,90]:[300,250],'publisher-sample',true,'publisher-sample',true])
            assert.equal(remote.length,1)
          }
        }
        await page.close()
      }
      console.log('Passed',placement,googleSample)
    } finally {
      if (child.exitCode===null && !child.signalCode) {
        const stopped = new Promise(resolve=>child.once('exit',resolve))
        child.kill()
        await stopped
      }
    }
  }
} finally {
  await writeFile(file,original)
  await browser.close()
}
