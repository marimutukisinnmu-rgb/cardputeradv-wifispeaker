#include <Arduino.h>
#include <M5Cardputer.h>
#include <WiFi.h>
#include <WiFiUdp.h>

#include <cstring>

#include "config.h"

namespace {

constexpr uint32_t kSampleRate = 48000;
constexpr size_t kChannels = 2;
constexpr size_t kBytesPerSample = sizeof(int16_t);
constexpr size_t kFramesPerUdpPacket = 240;  // 5 ms
constexpr size_t kUdpPayloadBytes =
    kFramesPerUdpPacket * kChannels * kBytesPerSample;
constexpr size_t kSequenceHeaderBytes = sizeof(uint32_t);
constexpr size_t kMaxUdpPacketBytes =
    kSequenceHeaderBytes + kUdpPayloadBytes;

constexpr size_t kPacketsPerAudioChunk = 4;  // 20 ms
constexpr size_t kAudioChunkBytes =
    kUdpPayloadBytes * kPacketsPerAudioChunk;
constexpr size_t kSamplesPerAudioChunk =
    kAudioChunkBytes / sizeof(int16_t);
constexpr UBaseType_t kAudioQueueLength = 6;  // 120 ms

struct AudioChunk {
  int16_t samples[kSamplesPerAudioChunk];
};

WiFiUDP udp;
QueueHandle_t audioQueue = nullptr;

uint8_t packetBuffer[kMaxUdpPacketBytes];
uint8_t assemblyBuffer[kAudioChunkBytes];

size_t assemblyOffset = 0;
uint32_t expectedSequence = 0;
bool hasExpectedSequence = false;

uint32_t receivedPackets = 0;
uint32_t rejectedPackets = 0;
uint32_t sequenceDiscontinuities = 0;
uint32_t queuedChunks = 0;
uint32_t queueOverruns = 0;
uint32_t playbackErrors = 0;

uint32_t readU32LittleEndian(const uint8_t* data) {
  return static_cast<uint32_t>(data[0])
      | (static_cast<uint32_t>(data[1]) << 8)
      | (static_cast<uint32_t>(data[2]) << 16)
      | (static_cast<uint32_t>(data[3]) << 24);
}

void drawStatus(const char* status) {
  auto& display = M5Cardputer.Display;
  display.fillScreen(TFT_BLACK);
  display.setTextColor(TFT_WHITE, TFT_BLACK);
  display.setTextSize(1);
  display.setCursor(4, 4);
  display.println("CardputerAdv Wi-Fi Speaker");
  display.println();
  display.printf("Wi-Fi: %s\n", WiFi.isConnected() ? "connected" : "offline");
  display.printf("IP: %s\n", WiFi.isConnected()
      ? WiFi.localIP().toString().c_str()
      : "--");
  display.printf("UDP: %u\n", AUDIO_UDP_PORT);
  display.printf("Audio: %lu Hz / PCM16 / Stereo\n",
                 static_cast<unsigned long>(kSampleRate));
  display.println();
  display.printf("State: %s\n", status);
  display.printf("RX packets: %lu\n",
                 static_cast<unsigned long>(receivedPackets));
  display.printf("Queued: %lu\n",
                 static_cast<unsigned long>(queuedChunks));
  display.printf("Seq gaps: %lu\n",
                 static_cast<unsigned long>(sequenceDiscontinuities));
  display.printf("Queue drops: %lu\n",
                 static_cast<unsigned long>(queueOverruns));
  display.printf("Play errors: %lu\n",
                 static_cast<unsigned long>(playbackErrors));
}

void playbackTask(void* parameter) {
  AudioChunk chunk{};

  for (;;) {
    if (xQueueReceive(audioQueue, &chunk, portMAX_DELAY) != pdTRUE) {
      continue;
    }

    const bool started = M5Cardputer.Speaker.playRaw(
        chunk.samples,
        kSamplesPerAudioChunk,
        kSampleRate,
        true,   // stereo
        1,      // repeat once
        0,      // virtual channel
        false   // do not interrupt another sound
    );

    if (!started) {
      ++playbackErrors;
      continue;
    }

    // Keep this task from submitting another chunk until this one finishes.
    while (M5Cardputer.Speaker.isPlaying()) {
      vTaskDelay(pdMS_TO_TICKS(1));
    }
  }
}

void connectWiFi() {
  WiFi.mode(WIFI_STA);
  WiFi.setSleep(false);
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);

  drawStatus("Connecting Wi-Fi");

  const uint32_t startedAt = millis();
  while (WiFi.status() != WL_CONNECTED &&
         millis() - startedAt < 30000) {
    delay(250);
  }
}

bool startUdp() {
  if (!udp.begin(AUDIO_UDP_PORT)) {
    Serial.printf("UDP bind failed on port %u\n", AUDIO_UDP_PORT);
    return false;
  }

  Serial.printf("UDP listening on %s:%u\n",
                WiFi.localIP().toString().c_str(),
                AUDIO_UDP_PORT);
  return true;
}

void receiveAudioPackets() {
  const int packetSize = udp.parsePacket();
  if (packetSize <= 0) {
    return;
  }

  if (packetSize != static_cast<int>(kMaxUdpPacketBytes)) {
    while (udp.available()) {
      udp.read();
    }
    ++rejectedPackets;
    return;
  }

  const int bytesRead = udp.read(packetBuffer, sizeof(packetBuffer));
  if (bytesRead != static_cast<int>(kMaxUdpPacketBytes)) {
    ++rejectedPackets;
    return;
  }

  const uint32_t sequence = readU32LittleEndian(packetBuffer);

  if (hasExpectedSequence && sequence != expectedSequence) {
    // The initial protocol has no PLC yet. Drop the incomplete 20 ms block
    // and resume assembly at the next packet received.
    assemblyOffset = 0;
    ++sequenceDiscontinuities;
  }

  expectedSequence = sequence + 1;
  hasExpectedSequence = true;

  memcpy(
      assemblyBuffer + assemblyOffset,
      packetBuffer + kSequenceHeaderBytes,
      kUdpPayloadBytes);

  assemblyOffset += kUdpPayloadBytes;
  ++receivedPackets;

  if (assemblyOffset == kAudioChunkBytes) {
    AudioChunk chunk{};
    memcpy(chunk.samples, assemblyBuffer, kAudioChunkBytes);

    if (xQueueSend(audioQueue, &chunk, 0) == pdTRUE) {
      ++queuedChunks;
    } else {
      ++queueOverruns;
    }

    assemblyOffset = 0;
  }
}

}  // namespace

void setup() {
  Serial.begin(115200);
  delay(200);

  auto config = M5.config();
  M5Cardputer.begin(config, true);
  M5Cardputer.Display.setRotation(1);
  M5Cardputer.Speaker.setVolume(220);

  Serial.println();
  Serial.println("Cardputer-Adv Wi-Fi Speaker");
  Serial.println("Audio format: 48 kHz, stereo, signed PCM16");
  Serial.printf("UDP port: %u\n", AUDIO_UDP_PORT);

  audioQueue = xQueueCreate(kAudioQueueLength, sizeof(AudioChunk));
  if (audioQueue == nullptr) {
    Serial.println("FATAL: audio queue allocation failed");
    drawStatus("Queue allocation failed");
    while (true) {
      delay(1000);
    }
  }

  const BaseType_t taskCreated = xTaskCreate(
      playbackTask,
      "audioPlayback",
      4096,
      nullptr,
      3,
      nullptr);

  if (taskCreated != pdPASS) {
    Serial.println("FATAL: playback task creation failed");
    drawStatus("Playback task failed");
    while (true) {
      delay(1000);
    }
  }

  connectWiFi();

  if (WiFi.status() != WL_CONNECTED) {
    Serial.println("Wi-Fi connection timed out. Restart to retry.");
    drawStatus("Wi-Fi connection failed");
    return;
  }

  Serial.printf("Wi-Fi connected. Device IP: %s\n",
                WiFi.localIP().toString().c_str());

  if (!startUdp()) {
    drawStatus("UDP bind failed");
    return;
  }

  drawStatus("Waiting for audio");
}

void loop() {
  M5Cardputer.update();

  if (WiFi.status() != WL_CONNECTED) {
    drawStatus("Wi-Fi disconnected");
    delay(250);
    return;
  }

  receiveAudioPackets();

  static uint32_t lastDisplayUpdate = 0;
  if (millis() - lastDisplayUpdate >= 1000) {
    drawStatus("Receiving / playing");
    lastDisplayUpdate = millis();

    Serial.printf(
        "RX=%lu rejected=%lu seq_gaps=%lu queued=%lu queue_drops=%lu play_errors=%lu\n",
        static_cast<unsigned long>(receivedPackets),
        static_cast<unsigned long>(rejectedPackets),
        static_cast<unsigned long>(sequenceDiscontinuities),
        static_cast<unsigned long>(queuedChunks),
        static_cast<unsigned long>(queueOverruns),
        static_cast<unsigned long>(playbackErrors));
  }

  delay(1);
}
