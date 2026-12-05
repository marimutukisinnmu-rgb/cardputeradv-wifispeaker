# CardputerAdv Wi-Fi Speaker — Project Context

最終更新: 2026-12-05

このファイルは、プロジェクトの別セッションでも開発経緯・現在の仕様・未解決事項を引き継げるようにまとめたもの。確定事項、実機で確認した事項、仮説を区別する。

## 1. プロジェクト概要

M5Stack M5Cardputer-Adv を Wi-Fi スピーカーとして動作させ、Windows PC のシステム音声をリアルタイム再生する。Bluetooth A2DP ではなく Wi-Fi/UDP 方式を採用。ESP32-S3 は Bluetooth Classic A2DP Sink をサポートしないため。

リポジトリ: https://github.com/marimutukisinnmu-rgb/cardputeradv-wifispeaker

主要ディレクトリ:
- `pc/`: Windows 側の音声キャプチャ・UDP 送信アプリ
- `fc/cardputeradvwifispeaker/`: Cardputer-Adv 側 PlatformIO ファームウェア
- `docs/`: 通信仕様・設計資料
- `context.md`: この引き継ぎ資料

## 2. ネットワーク構成

Cardputer-Adv 自身が Wi-Fi アクセスポイント(AP)になる。PC はその AP に直接接続し、PC から Cardputer-Adv に UDP 音声を送る。家庭用ルーター・インターネット接続は不要。

初期値:
- SSID: `CardputerSpeaker`
- AP IP: `192.168.4.1`
- UDP port: `5005`
- AP channel: 6
- 最大接続数: 1
- PC 側の既定送信先: `192.168.4.1:5005`

SSID/パスワードは `fc/cardputeradvwifispeaker/include/config.h` で設定。実パスワードを Git にコミットしない。`.gitignore` で config.h を除外し、`config.example.h` をテンプレートとして管理する。パスワードは WPA2 の要件を満たす8文字以上にする。

## 3. 現在の音声データ形式（初期テスト形式）

- Sample rate: 48,000 Hz
- Channels: 2 (stereo)
- Encoding: signed PCM16 little-endian
- 1 packet: 4-byte little-endian unsigned sequence number + 960-byte PCM payload
- 1 packet: 240 stereo frames = 5 ms
- UDP packet total: 964 bytes
- ファームウェアは4 packetを集めて20 ms分(3,840 bytes)の AudioChunk にまとめる
- Audio queue length: 6 chunks = 120 ms相当

これは動作確認用の暫定形式で、最終プロトコルとして確定したわけではない。PLC(Packet Loss Concealment)、タイムスタンプ、ジッターバッファ等は未実装。docs/protocol.md に Magic/Timestamp 等の案がある場合もドラフト扱い。

## 4. Windows PC 側

技術:
- C# / .NET 8
- NAudio 2.2.1
- WASAPI loopback capture
- Float32 入力を PCM16 に変換
- UDP で送信

確認済みだった入力フォーマット:
- 48 kHz
- 2 channels
- 32-bit IEEE Float
- block align 8
- byte rate 384,000

`pc/CardputerAdvWifiSpeaker/Program.cs` は以前はコンソールアプリ。既定の UDP 送信先は `192.168.4.1:5005`。コマンドライン引数 `[destination-ip] [udp-port]` で変更可能。

WASAPI キャプチャは標準の100 msバッファではなく、20 msを要求する `LowLatencyLoopbackCapture` を利用する変更を入れた。これは一定間隔の音声のぷつぷつを減らすための仮説に基づく調整。ユーザーの実機テストでは、変更後に音声がかなり滑らかになったが、よく聞くと一定間隔の小さなぷつぷつ音が残るとの報告がある。20 ms指定が実際の周期や遅延にどう影響したかは追加計測していない。

### Windows GUI / 音量機能の方針

ユーザーが Windows 側の音量調節機能を希望し、GUI化に同意済み。
次の実装方針:
- C# WinForms のシンプルな Windows GUI
- 音量スライダー 0〜100%
- 送信中でもリアルタイム変更
- 音量はPC側で PCM16 変換前の Float32 サンプルにゲインを掛けて実装
- クリッピング防止のため、ゲイン後の値を -1.0〜+1.0 に制限
- 100%を標準ゲインとし、100%超の増幅は初期実装では提供しない
- 送信開始/停止、送信先、送信統計を表示
- 既存の48 kHz / stereo / IEEE Float32という入力条件は当面維持

## 5. Cardputer-Adv ファームウェア

- PlatformIO project: `fc/cardputeradvwifispeaker/`
- ESP32-S3 / Arduino framework
- M5Cardputer library
- Wi-Fi AP + WiFiUDP
- M5Cardputer.Speaker.playRaw() で PCM16 stereo を再生
- `M5Cardputer.Speaker.setVolume(220)` を初期化時に設定
- playback task stack は 8192 bytes

以前、`audioPlayback` タスクで Stack canary watchpoint triggered が発生。ローカルの AudioChunk が3,840 bytesあり、タスクスタック4096 bytesでは不足する可能性が高かったため8192 bytesへ増やした。修正後の実機動作は別途確認すること。

現在の main.cpp では、playRaw() が非同期であることを考慮し、再生開始後に `M5Cardputer.Speaker.isPlaying()` が false になるまで playback task が待機してから同じローカル AudioChunk を再利用する。これはバッファ上書き競合を避けるための簡易策。ただし、この待機で再生キューの供給が間に合わず、音切れや周期的ノイズが発生しないかは未検証。将来は M5Unified のバッファ解放コールバックや複数バッファ方式を検討する。

ファームウェアの統計表示:
- RX packets
- Queued chunks
- Sequence gaps
- Queue drops
- Play errors

## 6. 実機・テスト履歴

- WASAPI loopback の録音を WAV 化し、VLC で正常再生できることを確認。
- Float32 → PCM16 変換コードのビルドエラー(CS0819)を修正し、ユーザーがテスト成功を報告。
- Python 標準ライブラリの UDP receiver を `pc/udp_receiver.py` に作成。デフォルトは127.0.0.1:5005、4-byte LE sequence + PCM16 payloadを受信して WAV 化するテスト用。
- C# sender と Python receiver の UDP 送受信テストで、ユーザーは16,530 packets送信・受信成功を報告。
- ただし、受信 WAV の再生・データ整合性は検証できていない。FFmpegで変換した際に認識された音声データが極端に短かったため、WAV検証は未解決。UDP受信成功と音声データ完全性は同義ではない。
- Cardputer-Adv を AP にする構成を採用し、PCの送信先を192.168.4.1へ変更。
- ファームウェア起動時に AP が見えず、シリアルログで `audioPlayback` の stack canary panic を確認。タスクスタックを4096から8192へ増やす修正を GitHub main にコミットした。
- その後、ユーザーは実機で音声が「ぷつぷつ」と鳴ると報告。
- PC側WASAPIキャプチャを100 msから20 ms要求に変更。ユーザーは「めちゃなめらか」になったが、よく聞くと一定間隔の小さなぷつぷつが残ると報告。
- 一定間隔という症状から、WASAPIのキャプチャ周期・UDP送信タイミング・ファームウェアのバッファ供給タイミングを優先して調べる。
- 現時点では完全なノイズ原因の特定・解消は未完了。

## 7. ビルド・開発メモ

- `.NET SDK`: 8.0.428 と 10.0.115 がインストールされていた。
- NuGet source:
  `dotnet nuget add source https://api.nuget.org/v3/index.json --name nuget.org`
- PC project path: `pc/CardputerAdvWifiSpeaker/`
- PlatformIO config は `platform = espressif32@6.7.0`, Arduino, board `esp32-s3-devkitc-1`, M5Cardputer Git dependency。
- M5Cardputer の公式Speaker API資料では、Cardputer / Cardputer-Adv対応。M5Stack board package 3.2.2以上、M5Cardputer 1.1.0以上、M5Unified 0.2.8以上、M5GFX 0.2.10以上が要件として記載されている。実際のPlatformIO依存バージョンと整合を確認すること。
- `zidoubirudo` はユーザーの自動ビルドスクリプト。
  - `zidoubirudo /gitno /f`: git pullをスキップしてビルドし、BINをF:\へコピー
  - `zidoubirudo /f`: git pullしてからビルドし、BINをF:\へコピー
- 以前の作業ディレクトリ: `E:\rise-\temp\cardputer-wifispeaker\fc\cardputeradvwifispeaker`（実際のパスは現在の環境で確認）。
- `pc/pc.csproj`, `pc/Program.cs`, `pc/bin`, `pc/obj` は誤って `dotnet new console` を pc 直下で実行した際にできた不要物として報告された。現在も存在するかは未確認。
- `fc/cardputeradv-wifispeaker/` (ハイフンあり) という古い重複フォルダがREADMEだけで存在していた。正規パスは `fc/cardputeradvwifispeaker/` (ハイフンなし)。古いフォルダがまだ残っているかは未確認。

## 8. Cardputer-Adv ハードウェア資料

ユーザー提供の設計資料・公式資料を参照。ピン情報は確定情報と推定/未確認を混同しない。

確認済みのピンマップ:
- I2C SDA/SCL: G8/G9
- ES8311 codec control I2C: G8/G9
- I2S SCLK: G41
- I2S ASDOUT: G46
- I2S LRCK: G43
- I2S DSDIN: G42
- BMI270 I2C: G8/G9
- Keyboard TCA8418 I2C: G8/G9
- Keyboard INT: G11
- microSD CS G12, MOSI G14, CLK G40, MISO G39
- Grove G2/G1

推定・未確認:
- ES8311 I2C address 0x18 は推定で未確認
- MCLK source は不明
- ESP32-S3FN8は8MB Flash/PSRAMなしと推定
- ヘッドホンジャック挿入時に内蔵スピーカーアンプが停止するという記載あり（実機条件は資料参照）

公式資料:
- Cardputer-Adv: https://docs.m5stack.com/ja/core/Cardputer-Adv
- M5Cardputer library: https://github.com/m5stack/M5Cardputer
- Speaker API: https://docs.m5stack.com/ja/arduino/m5cardputer/speaker
- M5Unified Speaker class: https://docs.m5stack.com/ja/arduino/m5unified/speaker_class

## 9. 次にやること / 未解決事項

1. Windows PCアプリをWinForms GUI化し、0〜100%のリアルタイム音量スライダーを追加する。
2. GUI版の .NET 8 Windows target でビルド確認する。
3. Windows側音量スライダーが送信中に効くか実機確認する。
4. 一定間隔の小さなぷつぷつ音を切り分ける。WASAPI DataAvailableの到着時刻、送信パケット間隔、Cardputer側RX/sequence/queue統計を記録する。
5. playRaw()のバッファ寿命と再生キューの扱いをM5Unified実装・API仕様に照らして検証する。
6. UDPのパケット欠損・順序乱れへの対応、ジッターバッファ、PLCを検討する。
7. 暫定パケット形式を正式化する前に、protocol.mdと実装の整合を取る。
8. PlatformIO依存ライブラリとM5Stack公式要件の整合を確認する。
9. 必要に応じてユーザーの `zidoubirudo /f` でpull/build/BINコピーし、実機テストする。

## 10. 開発上の注意

- 実機で確認したこと、コードから推測したこと、未検証のことを明確に分ける。
- 音質改善を断定しない。ユーザーが実機で確認した結果を基準にする。
- APパスワードや個人情報を context.md に記録しない。
- プロトコルはまだ暫定。変更時はPC送信側とファームウェア受信側を同時に更新する。
