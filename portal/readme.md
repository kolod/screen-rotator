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

All bodies are JSON.

| Method | Path | Body / response |
|---|---|---|
| GET | `/api/status` | `{id, version, rotation, accel:{x,y,z}, wifi:{ssid, connected, ip, rssi}, server:{host, port, name, registered}}` |
| GET | `/api/networks` | `[{ssid, rssi, secure}]` |
| POST | `/api/wifi` | `{ssid, password}` → `{ok}` |
| POST | `/api/server` | `{name, host, port}` → `{ok}`; empty `host` means find the PC app via mDNS |

`rotation` is 0, 90, 180, 270, or -1 when unknown.
Keep `src/lib/api.ts`, `scripts/mock-device.ts` and the firmware in step with this table.
