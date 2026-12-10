<script lang="ts">
  import { onMount } from 'svelte'
  import { api, type Network, type Status } from './lib/api'

  let status = $state<Status | null>(null)
  let error = $state('')

  let networks = $state<Network[]>([])
  let scanning = $state(false)
  let ssid = $state('')
  let password = $state('')

  let deviceName = $state('')
  let serverHost = $state('')
  let serverPort = $state(4210)

  let message = $state('')

  async function refresh() {
    try {
      status = await api.status()
      error = ''
    } catch (e) {
      error = String(e)
    }
  }

  async function scan() {
    scanning = true
    try {
      networks = (await api.networks()).sort((a, b) => b.rssi - a.rssi)
    } catch (e) {
      error = String(e)
    } finally {
      scanning = false
    }
  }

  async function saveWifi(event: SubmitEvent) {
    event.preventDefault()
    await api.saveWifi(ssid, password)
    message = `Connecting to ${ssid}…`
    password = ''
  }

  async function saveServer(event: SubmitEvent) {
    event.preventDefault()
    await api.saveServer(deviceName, serverHost, serverPort)
    message = 'Server settings saved'
  }

  onMount(() => {
    refresh().then(() => {
      if (status) {
        ssid = status.wifi.ssid
        deviceName = status.server.name
        serverHost = status.server.host
        serverPort = status.server.port
      }
    })
    scan()
    const timer = setInterval(refresh, 1000)
    return () => clearInterval(timer)
  })
</script>

<main>
  <h1>Screen Rotator</h1>
  {#if status}<p class="muted">{status.id} · firmware {status.version}</p>{/if}

  {#if error}<p class="error">{error}</p>{/if}
  {#if message}<p class="ok">{message}</p>{/if}

  <section>
    <h2>Status</h2>
    {#if status}
      <dl>
        <dt>Rotation</dt>
        <dd>{status.rotation >= 0 ? `${status.rotation}°` : 'unknown'}</dd>
        <dt>Sensor</dt>
        <dd>x {status.accel.x.toFixed(2)} · y {status.accel.y.toFixed(2)} · z {status.accel.z.toFixed(2)} g</dd>
        <dt>Wi-Fi</dt>
        <dd>
          {#if status.wifi.connected}{status.wifi.ssid} · {status.wifi.ip} · {status.wifi.rssi} dBm{:else}not connected{/if}
        </dd>
        <dt>Server</dt>
        <dd>{status.server.registered ? `registered at ${status.server.host}` : 'not registered'}</dd>
      </dl>
    {:else}
      <p class="muted">Loading…</p>
    {/if}
  </section>

  <section>
    <h2>Home network</h2>
    <form onsubmit={saveWifi}>
      <label>
        Network
        <select bind:value={ssid} required>
          <option value="" disabled>Select a network</option>
          {#each networks as n (n.ssid)}
            <option value={n.ssid}>{n.ssid} ({n.rssi} dBm{n.secure ? '' : ', open'})</option>
          {/each}
        </select>
      </label>
      <button type="button" onclick={scan} disabled={scanning}>{scanning ? 'Scanning…' : 'Rescan'}</button>
      <label>
        Password
        <input type="password" bind:value={password} autocomplete="current-password" />
      </label>
      <button type="submit" disabled={!ssid}>Connect</button>
    </form>
  </section>

  <section>
    <h2>PC app</h2>
    <form onsubmit={saveServer}>
      <label>
        Device name
        <input bind:value={deviceName} placeholder="Left monitor" required />
      </label>
      <label>
        Server address
        <input bind:value={serverHost} placeholder="found automatically" />
      </label>
      <label>
        Port
        <input type="number" bind:value={serverPort} min="1" max="65535" />
      </label>
      <button type="submit">Save</button>
    </form>
  </section>
</main>
