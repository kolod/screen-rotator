// Device HTTP API. Described in ../../readme.md; mocked in ../../scripts/mock-device.ts.

export interface Status {
  id: string
  version: string
  rotation: 0 | 90 | 180 | 270 | -1
  accel: { x: number; y: number; z: number }
  wifi: { ssid: string; connected: boolean; ip: string; rssi: number }
  server: { host: string; port: number; name: string; registered: boolean }
}

export interface Network {
  ssid: string
  rssi: number
  secure: boolean
}

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await fetch(path, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  })
  if (!res.ok) throw new Error(`${method} ${path}: ${res.status}`)
  return res.json() as Promise<T>
}

export const api = {
  status: () => request<Status>('GET', '/api/status'),
  networks: () => request<Network[]>('GET', '/api/networks'),
  saveWifi: (ssid: string, password: string) => request('POST', '/api/wifi', { ssid, password }),
  saveServer: (name: string, host: string, port: number) => request('POST', '/api/server', { name, host, port }),
}
