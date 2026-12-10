import type { Plugin } from 'vite'

// Fake device API for `npm run dev` without hardware.
// Keep it in step with the API description in ../readme.md.
export function mockDevice(): Plugin {
  const state = {
    wifi: { ssid: '', connected: false, ip: '', rssi: 0 },
    server: { host: '', port: 4210, name: 'Monitor', registered: false },
  }

  const json = (res: import('node:http').ServerResponse, body: unknown) => {
    res.setHeader('Content-Type', 'application/json')
    res.end(JSON.stringify(body))
  }

  const readBody = (req: import('node:http').IncomingMessage) =>
    new Promise<any>((resolve) => {
      let data = ''
      req.on('data', (c) => (data += c))
      req.on('end', () => resolve(data ? JSON.parse(data) : {}))
    })

  return {
    name: 'mock-device',
    configureServer(server) {
      server.middlewares.use(async (req, res, next) => {
        const url = req.url ?? ''
        if (!url.startsWith('/api/')) return next()

        if (req.method === 'GET' && url === '/api/status') {
          const t = Date.now() / 3000
          return json(res, {
            id: 'screen-rotator-b9c4',
            version: 'dev',
            rotation: 0,
            accel: { x: +Math.sin(t).toFixed(2), y: -+Math.cos(t).toFixed(2), z: 0.05 },
            wifi: state.wifi,
            server: state.server,
          })
        }
        if (req.method === 'GET' && url === '/api/networks') {
          return json(res, [
            { ssid: 'HomeNet', rssi: -48, secure: true },
            { ssid: 'HomeNet-5G', rssi: -61, secure: true },
            { ssid: 'Guest', rssi: -77, secure: false },
          ])
        }
        if (req.method === 'POST' && url === '/api/wifi') {
          const body = await readBody(req)
          state.wifi = { ssid: body.ssid, connected: true, ip: '192.168.1.42', rssi: -50 }
          return json(res, { ok: true })
        }
        if (req.method === 'POST' && url === '/api/server') {
          const body = await readBody(req)
          state.server = { ...state.server, ...body, registered: Boolean(body.host) }
          return json(res, { ok: true })
        }
        res.statusCode = 404
        json(res, { error: 'not found' })
      })
    },
  }
}
