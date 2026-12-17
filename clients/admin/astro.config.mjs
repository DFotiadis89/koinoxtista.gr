import { defineConfig } from 'astro/config'
import react from '@astrojs/react'
import markdoc from '@astrojs/markdoc'
import keystatic from '@keystatic/astro'

export default defineConfig({
  output: 'static',
  integrations: [react(), markdoc(), keystatic()],
  server: { host: '127.0.0.1', port: 4322 }
})
