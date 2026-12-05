# Ubuntu Server Deployment Guide

This guide sets up an Ubuntu Server machine to run `ScreenServer` + `HighscoreService.Screen` in Docker. The Blazor WebAssembly kiosk UI (`ScreenServer.Kiosk`) is served over HTTP so it can be opened by a local browser **or** a separate kiosk media player on the LAN.

## 1. Install mDNS (`avahi-daemon`) for Hostname Resolution

```bash
sudo apt-get update
sudo apt-get install -y --no-install-recommends avahi-daemon
```

With `avahi-daemon` running, this host is reachable on the LAN as `http://<hostname>.local:5295` without static IPs or DNS.

## 2. Configure Environment (`.env`)

From `src/services/ScreenServer/`:

```bash
cp .env.example .env
```

Edit `.env` for this screen server:
- Set unique `SCREEN_NODE_ID`, `SCREEN_MAC_ADDRESS`, `SCREEN_NAME`, and `SCREEN_LOCATION`.
- Leave `SCREEN_ADVERTISED_URL=` empty for DHCP/dynamic IPs (peers automatically derive each screen's IP from the UDP broadcast source address).
- **External mode (separate Ubuntu machine on LAN):** set `SCREEN_MANAGER_URL` and `HIGHSCORE_HUB_URL` to the central server's mDNS hostname (e.g. `http://oekolariet-hub.local:5290`), then run:
  ```bash
  docker compose up -d --build
  ```
- **Internal mode (same Docker host as `microservices-net`):** keep `SCREEN_MANAGER_URL=http://host.docker.internal:8088/screen-manager` and `HIGHSCORE_HUB_URL=http://127.0.0.1:8088/highscore-hub`, then run:
  ```bash
  docker compose -f docker-compose.yml -f docker-compose.internal.yml up -d --build
  ```

## 3. Open LAN Firewall Ports

```bash
sudo ufw allow 5295/tcp comment "ScreenServer Kiosk UI and API"
sudo ufw allow 5281/tcp comment "HighscoreService peer delta pull API"
sudo ufw allow 47890/udp comment "HighscoreService UDP peer discovery"
```

## 4. Open the Kiosk UI

Point your local browser or external kiosk media player at:
- Same machine: `http://localhost:5295`
- Separate kiosk media player on LAN: `http://<server-hostname>.local:5295` (check `docker compose logs screen-server` for the startup URL).
