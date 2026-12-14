<script lang="ts">
  import { onMount } from 'svelte'
  import { api, MAX_SAVED_NETWORKS, type Network, type SavedNetwork, type Status } from './lib/api'

  let status = $state<Status | null>(null)
  let error = $state('')

  let saved = $state<SavedNetwork[]>([])
  let networks = $state<Network[]>([])
  let scanning = $state(false)
  let ssid = $state('')
  let password = $state('')

  let deviceName = $state('')
  let serverHost = $state('')
  let serverPort = $state(4210)

  let newPassword = $state('')
  let confirmPassword = $state('')

  let message = $state('')

  async function savePassword(event: SubmitEvent) {
    event.preventDefault()
    if (newPassword !== confirmPassword) {
      error = 'Passwords do not match'
      return
    }
    try {
      await api.setPassword(newPassword)
      message = 'Password saved. The browser will ask for it: user "admin".'
      newPassword = confirmPassword = ''
    } catch (e) {
      error = String(e)
    }
  }

  async function factoryReset() {
    if (!confirm('Erase all settings (networks, PC app, password) and restart the device?')) return
    try {
      await api.factoryReset()
      message = `Settings erased. The device restarts and opens its setup network ${status?.id ?? ''}.`
    } catch (e) {
      error = String(e)
    }
  }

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

  async function loadSaved() {
    try {
      saved = await api.savedNetworks()
    } catch (e) {
      error = String(e)
    }
  }

  const isSaved = (name: string) => saved.some((n) => n.ssid === name)
  const isFull = $derived(saved.length >= MAX_SAVED_NETWORKS)

  async function saveNetwork(event: SubmitEvent) {
    event.preventDefault()
    try {
      const updating = isSaved(ssid)
      await api.saveNetwork(ssid, password)
      message = updating ? `Password for ${ssid} updated` : `${ssid} saved`
      password = ''
      ssid = ''
      await loadSaved()
    } catch (e) {
      error = String(e)
    }
  }

  async function forget(name: string) {
    if (!confirm(`Forget ${name}?`)) return
    try {
      await api.forgetNetwork(name)
      message = `${name} removed`
      await loadSaved()
    } catch (e) {
      error = String(e)
    }
  }

  async function saveServer(event: SubmitEvent) {
    event.preventDefault()
    await api.saveServer(deviceName, serverHost, serverPort)
    message = 'Server settings saved'
  }

  onMount(() => {
    refresh().then(() => {
      if (status) {
        deviceName = status.server.name
        serverHost = status.server.host
        serverPort = status.server.port
      }
    })
    loadSaved()
    scan()
    const timer = setInterval(refresh, 1000)
    return () => clearInterval(timer)
  })
</script>

<header>
  <div class="bar">
    <h1>Screen Rotator</h1>
    {#if status}<span class="muted">{status.id} · firmware {status.version}</span>{/if}
  </div>
</header>

<main>
  {#if error || message}
    <div class="notice" class:error={!!error} class:ok={!error} role="status">{error || message}</div>
  {/if}

  <section class="card status" aria-labelledby="status-title">
    <h2 id="status-title">Status</h2>
    {#if status}
      <div class="tiles">
        <div class="tile">
          <span class="label">Sensor</span>
          {#if status.sensorOk}
            <span class="value">{status.still ? 'At rest' : 'Moving'}</span>
            <span class="muted mono">
              x {status.accel.x.toFixed(2)} · y {status.accel.y.toFixed(2)} · z {status.accel.z.toFixed(2)} g
            </span>
          {:else}
            <span class="value error">Not responding</span>
          {/if}
        </div>
        <div class="tile">
          <span class="label">Wi-Fi</span>
          {#if status.wifi.connected}
            <span class="value">{status.wifi.ssid}</span>
            <span class="muted">{status.wifi.ip} · {status.wifi.rssi} dBm</span>
          {:else}
            <span class="value">Not connected</span>
          {/if}
        </div>
        <div class="tile">
          <span class="label">PC app</span>
          <span class="value">{status.server.registered ? 'Registered' : 'Not registered'}</span>
          <span class="muted">{status.server.host || 'broadcast'} : {status.server.port}</span>
        </div>
      </div>
    {:else}
      <p class="muted">Loading…</p>
    {/if}
  </section>

  <section class="card wifi">
    <h2>Wi-Fi networks</h2>
    <p class="muted">
      The device connects to the strongest saved network in range. Up to {MAX_SAVED_NETWORKS} networks.
    </p>

    {#if saved.length}
      <ul class="saved">
        {#each saved as n (n.ssid)}
          <li>
            <span>
              {n.ssid}
              {#if status?.wifi.connected && status.wifi.ssid === n.ssid}<span class="ok">· connected</span>{/if}
            </span>
            <button type="button" onclick={() => forget(n.ssid)}>Forget</button>
          </li>
        {/each}
      </ul>
    {:else}
      <p class="muted">No saved networks.</p>
    {/if}

    <h3>Add network</h3>
    <form onsubmit={saveNetwork}>
      <label>
        Network
        <span class="row">
          <input bind:value={ssid} list="scanned" placeholder="Pick from the list or type a name" required />
          <button type="button" onclick={scan} disabled={scanning}>{scanning ? 'Scanning…' : 'Rescan'}</button>
        </span>
        <datalist id="scanned">
          {#each networks as n (n.ssid)}
            <option value={n.ssid}>{n.rssi} dBm{n.secure ? '' : ', open'}{isSaved(n.ssid) ? ', saved' : ''}</option>
          {/each}
        </datalist>
      </label>
      <label>
        Password
        <input type="password" bind:value={password} autocomplete="new-password" />
      </label>
      {#if isFull && !isSaved(ssid)}
        <p class="error">The list is full: forget a network first.</p>
      {/if}
      <button type="submit" disabled={!ssid || (isFull && !isSaved(ssid))}>
        {isSaved(ssid) ? 'Update password' : 'Save'}
      </button>
    </form>
  </section>

  <section class="card server">
    <h2>PC app</h2>
    <form onsubmit={saveServer}>
      <label>
        Device name
        <input bind:value={deviceName} placeholder="Left monitor" required />
      </label>
      <label>
        Server address
        <input bind:value={serverHost} placeholder="empty = broadcast to the local network" />
      </label>
      <label>
        Port
        <input type="number" bind:value={serverPort} min="1" max="65535" />
      </label>
      <button type="submit">Save</button>
    </form>
  </section>

  <section class="card password">
    <h2>Device password</h2>
    <p class="muted">
      {#if status?.passwordSet}
        Protects this page and firmware updates over Wi-Fi. User name: admin.
      {:else}
        <span class="error">Not set:</span> anyone on the network can change the settings.
      {/if}
    </p>
    <form onsubmit={savePassword}>
      <label>
        New password
        <input type="password" bind:value={newPassword} minlength="8" maxlength="64" autocomplete="new-password" required />
      </label>
      <label>
        Repeat password
        <input type="password" bind:value={confirmPassword} autocomplete="new-password" required />
      </label>
      <button type="submit">{status?.passwordSet ? 'Change password' : 'Set password'}</button>
    </form>
  </section>

  <section class="card reset">
    <div>
      <h2>Reset</h2>
      <p class="muted">
        Erases networks, PC app settings and the password. Also available over USB serial: type
        <code>factory-reset</code>.
      </p>
    </div>
    <button type="button" class="danger" onclick={factoryReset}>Factory reset</button>
  </section>
</main>
