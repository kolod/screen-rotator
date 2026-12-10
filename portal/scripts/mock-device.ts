import type { Plugin } from 'vite'

// Fake device API for `npm run dev` without hardware.
// Keep it in step with the API description in ../readme.md.
export function mockDevice(): Plugin {
  const MAX_SAVED = 5
  const saved = new Map<string, string>([['HomeNet', 'secret']])
  const state = {
    wifi: { ssid: 'HomeNet', connected: true, ip: '192.168.1.42', rssi: -48 },
    server: { host: '', port: 4210, name: 'Monitor', registered: false },
    password: '',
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
            sensorOk: true,
            accel: { x: +Math.sin(t).toFixed(2), y: -+Math.cos(t).toFixed(2), z: 0.05 },
            wifi: { ...state.wifi, setupAp: false },
            server: state.server,
            passwordSet: state.password !== '',
          })
        }
        if (req.method === 'GET' && url === '/api/networks') {
          return json(res, [
            { ssid: 'HomeNet', rssi: -48, secure: true },
            { ssid: 'HomeNet-5G', rssi: -61, secure: true },
            { ssid: 'Guest', rssi: -77, secure: false },
          ])
        }
        if (req.method === 'GET' && url === '/api/wifi') {
          return json(res, [...saved.keys()].map((ssid) => ({ ssid })))
        }
        if (req.method === 'POST' && url === '/api/wifi') {
          const body = await readBody(req)
          if (!saved.has(body.ssid) && saved.size >= MAX_SAVED) {
            res.statusCode = 409
            return json(res, { error: `at most ${MAX_SAVED} networks` })
          }
          saved.set(body.ssid, body.password)
          return json(res, { ok: true })
        }
        if (req.method === 'DELETE' && url.startsWith('/api/wifi?')) {
          const ssid = new URLSearchParams(url.split('?')[1]).get('ssid') ?? ''
          saved.delete(ssid)
          return json(res, { ok: true })
        }
        // The mock does not enforce the password: browsers would then keep
        // asking for it on every dev-server reload.
        if (req.method === 'POST' && url === '/api/password') {
          const body = await readBody(req)
          if (typeof body.password !== 'string' || body.password.length < 8 || body.password.length > 64) {
            res.statusCode = 400
            return json(res, { error: 'password must be 8-64 characters' })
          }
          state.password = body.password
          return json(res, { ok: true })
        }
        if (req.method === 'POST' && url === '/api/factory-reset') {
          saved.clear()
          state.password = ''
          state.wifi = { ssid: '', connected: false, ip: '', rssi: 0 }
          state.server = { host: '', port: 4210, name: '', registered: false }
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
