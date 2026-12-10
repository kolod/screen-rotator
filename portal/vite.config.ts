import { svelte } from '@sveltejs/vite-plugin-svelte'
import { defineConfig } from 'vite'
import { viteSingleFile } from 'vite-plugin-singlefile'
import { mockDevice } from './scripts/mock-device.ts'

// The portal is served by the ESP8266 as one gzipped HTML file,
// so all JS and CSS are inlined into dist/index.html.
//
// Dev server:
//   npm run dev                                  -> fake device API (scripts/mock-device.ts)
//   DEVICE=http://screen-rotator.local npm run dev -> proxy /api to a real device
const device = process.env.DEVICE

export default defineConfig({
  plugins: [svelte(), viteSingleFile({ removeViteModuleLoader: true }), ...(device ? [] : [mockDevice()])],
  server: device ? { proxy: { '/api': device } } : {},
  build: {
    target: 'es2020',
  },
})
