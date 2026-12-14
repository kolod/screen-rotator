// Device HTTP API. Described in ../../readme.md; mocked in ../../scripts/mock-device.ts.

export interface Status {
  id: string
  version: string
  /** No movement for a moment; the PC app is sent the gravity vector only then. */
  still: boolean
  sensorOk: boolean
  accel: { x: number; y: number; z: number }
  wifi: { ssid: string; connected: boolean; ip: string; rssi: number; setupAp: boolean }
  server: { host: string; port: number; name: string; registered: boolean }
  passwordSet: boolean
}

export interface Network {
  ssid: string
  rssi: number
  secure: boolean
}

// A saved network. The device never sends passwords back.
export interface SavedNetwork {
  ssid: string
}

export const MAX_SAVED_NETWORKS = 5

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const res = await fetch(path, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  })
  if (!res.ok) {
    const detail = await res.json().then((b) => b.error as string, () => '')
    throw new Error(detail || `${method} ${path}: ${res.status}`)
  }
  return res.json() as Promise<T>
}

export const api = {
  status: () => request<Status>('GET', '/api/status'),
  networks: () => request<Network[]>('GET', '/api/networks'),
  savedNetworks: () => request<SavedNetwork[]>('GET', '/api/wifi'),
  // Adds a network, or replaces the password of one already saved.
  saveNetwork: (ssid: string, password: string) => request('POST', '/api/wifi', { ssid, password }),
  forgetNetwork: (ssid: string) => request('DELETE', `/api/wifi?ssid=${encodeURIComponent(ssid)}`),
  saveServer: (name: string, host: string, port: number) => request('POST', '/api/server', { name, host, port }),
  // After this the browser asks for user "admin" and this password.
  setPassword: (password: string) => request('POST', '/api/password', { password }),
  // Erases all settings and restarts the device.
  factoryReset: () => request('POST', '/api/factory-reset'),
}
