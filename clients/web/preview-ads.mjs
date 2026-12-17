import { readFile } from 'node:fs/promises'
import { fileURLToPath } from 'node:url'
import { build, preview } from 'astro'

process.chdir(fileURLToPath(new URL('.', import.meta.url)))
process.env.IFAISTOS_EDITOR = '0'
process.env.ASTRO_TELEMETRY_DISABLED = '1'
const config = JSON.parse(await readFile('../admin/src/content/advertising.json', 'utf8'))
const choices = ['footer', 'inline', 'sidebar']
const placement = choices.includes(config?.placement) ? config.placement : 'off'
process.env.AD_LAB_PLACEMENT = placement
process.env.AD_LAB_SAMPLE = placement !== 'off' && config.googleSample === true ? 'yes' : 'no'
process.env.AD_LAB_GUIDE = 'yes'
const options = {
  outDir: './node_modules/.ad-lab',
  server: { host: '127.0.0.1', port: 4391 },
  logLevel: 'error'
}
await build(options)
const server = await preview(options)
console.log('Ad preview', placement, 'http://127.0.0.1:' + (server.port ?? options.server.port) + '/guide/expenses/')
