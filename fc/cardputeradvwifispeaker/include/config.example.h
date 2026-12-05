#pragma once

// Cardputer-Adv creates this Wi-Fi access point.
// Connect the Windows PC to this network before starting the sender.
#define WIFI_AP_SSID "CardputerSpeaker"
#define WIFI_AP_PASSWORD "change-this-password"

// ESP32 SoftAP settings.
#define WIFI_AP_CHANNEL 6
#define WIFI_AP_MAX_CONNECTIONS 1

// UDP port must match the PC sender.
#define AUDIO_UDP_PORT 5005
