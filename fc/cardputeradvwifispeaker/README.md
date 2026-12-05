# Cardputer-Adv Wi-Fi Speaker Firmware

Arduino firmware for making the Cardputer-Adv a Wi-Fi access point (AP), receiving the project's initial UDP PCM audio test stream, and playing it through the Cardputer-Adv speaker / 3.5 mm output.

> Initial hardware-integration build. It has not yet been compiled or verified on a physical Cardputer-Adv. Treat the first device test as a bring-up test, not a finished low-latency player.

## Network topology

The Cardputer-Adv creates its own Wi-Fi network. The Windows PC connects directly to it; a home router or internet connection is not required.

| Setting | Value |
|---|---|
| Wi-Fi mode | Access Point (AP) |
| Default SSID | `CardputerSpeaker` |
| Default AP IP | `192.168.4.1` |
| UDP port | `5005` |
| AP channel | `6` |
| Maximum clients | `1` |

Change the AP SSID and password in `include/config.h`. Use a password of at least 8 characters. The example password is only a placeholder; replace it before use.

## Current wire format

This firmware matches the temporary PC UDP sender test format:

| Field | Size | Value |
|---|---:|---|
| Sequence | 4 bytes | Unsigned 32-bit little-endian |
| Audio payload | 960 bytes | Signed PCM16 little-endian, stereo, 48 kHz |
| Total UDP datagram | 964 bytes | 5 ms of audio |

Four consecutive packets are assembled into a 20 ms audio block before playback. The firmware uses a FreeRTOS queue between UDP reception and playback.

This is a temporary test format. It is **not** the final protocol in `docs/protocol.md`; Magic, Timestamp, protocol version, jitter-buffer policy, and PLC are not implemented yet.

## Requirements

- M5Stack Cardputer-Adv
- Arduino IDE or PlatformIO
- M5Stack board package >= 3.2.2
- Board: `M5Cardputer`
- M5Cardputer library >= 1.1.0
- M5Unified >= 0.2.8
- M5GFX >= 0.2.10

The project uses the official M5Cardputer library. The official Speaker API is used for PCM playback; ES8311/I2S pins are managed by the library rather than configured directly here.

## Configure the AP

Copy:

```text
include/config.example.h
```

to:

```text
include/config.h
```

Then edit `WIFI_AP_SSID` and `WIFI_AP_PASSWORD`. The password must be at least 8 characters. Keep `config.h` private; do not commit credentials.

## Build and upload with PlatformIO

Open this directory as the PlatformIO project:

```powershell
cd fc/cardputeradvwifispeaker
Copy-Item .\include\config.example.h .\include\config.h
# Edit include\config.h and change the AP password.
pio run
pio run --target upload
pio device monitor
```

If PlatformIO is not available as a command, run the same targets from the PlatformIO IDE.

## Device test

1. Flash the firmware and open the serial monitor at 115200 baud.
2. Confirm that the display shows the AP SSID and IP address `192.168.4.1`.
3. Connect the Windows PC to the Cardputer-Adv Wi-Fi network using the configured password.
4. Run the PC sender with `192.168.4.1` as its destination (or omit the address to use the default).
5. Confirm that RX packet and queued-block counters increase and audio is audible.

## Current limitations

- No jitter buffer or packet-loss concealment (PLC).
- A sequence discontinuity discards the incomplete 20 ms assembly block.
- Queue overflow drops the incoming audio block.
- The firmware currently expects exactly 964-byte UDP datagrams.
- No real-device build or playback test has been completed yet.

## Hardware notes

The Cardputer-Adv uses ES8311 + NS4150B audio hardware. The official M5Cardputer Speaker API handles codec and I2S setup. The published Adv I2S signal mapping is SCLK=G41, LRCK=G43, ASDOUT=G46, DSDIN=G42; this firmware intentionally avoids directly driving those pins.
