# Device web portal

Setup page served by the device: home Wi-Fi, PC app registration and live status.
Svelte 5 + TypeScript, built with Vite into a single HTML file that the firmware embeds.

## Commands

```sh
npm install
npm run dev      # dev server with a fake device API (scripts/mock-device.ts)
npm run build    # build and regenerate ../firmware/include/portal_html.h
npm run check    # type-check
```

To develop against a real device instead of the mock, point the dev server at it:

```sh
DEVICE=http://screen-rotator.local npm run dev        # bash
$env:DEVICE="http://screen-rotator.local"; npm run dev  # PowerShell
```

## How it gets into the firmware

`npm run build` inlines all JS and CSS into `dist/index.html`, gzips it and writes it
as a byte array to `firmware/include/portal_html.h`. The firmware sends that array as-is
with `Content-Encoding: gzip`, so the ESP8266 does no compression and needs no file system.
The generated header is committed, so the firmware builds without Node.js.
Run `npm run build` after every portal change, then rebuild the firmware.

## Device API

All bodies are JSON. Errors return `{error: "<message>"}` with a 4xx/5xx status.

When a device password is set, every request needs HTTP Basic auth with user `admin`
and that password; the browser asks for it once when the page opens.

| Method | Path | Body / response |
|---|---|---|
| GET | `/` | The portal page (gzipped HTML) |
| GET | `/api/status` | `{id, version, sensorOk, still, accel:{x,y,z}, wifi:{ssid, connected, ip, rssi, setupAp}, server:{host, port, name, registered}, passwordSet}` |
| GET | `/api/networks` | Scan for networks in range: `[{ssid, rssi, secure}]`. Takes about 2 s |
| GET | `/api/wifi` | Saved networks: `[{ssid}]`. Passwords are never returned |
| POST | `/api/wifi` | `{ssid, password}` → `{ok}`. Adds a network, or replaces the password of a saved one. Password empty (open network) or 8-64 characters. `409` when 5 networks are already saved |
| DELETE | `/api/wifi?ssid=<name>` | Forgets a saved network → `{ok}` |
| POST | `/api/server` | `{name, host, port}` → `{ok}`; empty `host` means broadcast on the local network |
| POST | `/api/password` | `{password}` (8-64 characters) → `{ok}`. Sets the device password, also used for OTA updates |
| POST | `/api/factory-reset` | Erases all settings and restarts → `{ok}` |

`accel` is the raw accelerometer reading in g; `still` is true when the device has not moved
for a moment. The device does not know the screen rotation: the PC app works it out from the
gravity vector and the device's calibration.
The device keeps up to 5 networks and connects to the strongest one in range, so it can move between home, office and a hotspot without new setup.
Keep `src/lib/api.ts`, `scripts/mock-device.ts` and `firmware/src/web.cpp` in step with this table.
