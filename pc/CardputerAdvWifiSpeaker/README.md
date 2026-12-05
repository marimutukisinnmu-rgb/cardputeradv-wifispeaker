# CardputerAdv Wi-Fi Speaker - PC

PC 側の音声取得・変換・UDP 送信アプリケーションです。

## 現在の実装

- .NET 8 コンソールアプリ
- NAudio 2.2.1
- WASAPI ループバックによる既定再生デバイスの音声キャプチャ
- IEEE Float32 音声を Signed PCM 16-bit に変換
- PCM16 音声を UDP で送信するループバックテスト
- 送信先は `127.0.0.1:5005`（同じ PC 上の Python 受信プログラム）
- 5 ms ごとの音声ペイロード（960 bytes）
- テスト用ヘッダーは 4-byte little-endian sequence number

この UDP テストのパケット形式は動作確認専用です。Cardputer-Adv 用の正式な通信プロトコルではありません。正式仕様は `../../docs/protocol.md` で別途設計します。

現在の送信テストは、入力が 48 kHz / 2 チャンネル / IEEE Float32 であることを前提にしています。異なる形式の場合は送信を開始せず、エラーを表示します。

## 必要環境

- Windows
- .NET 8 SDK
- Python 3.10 以降（受信テスト用、標準ライブラリのみ）

## UDP ループバックテスト

最初にリポジトリの `pc` ディレクトリで Python 受信側を起動します。

```powershell
cd pc
python udp_receiver.py
```

受信側が `127.0.0.1:5005` で待ち受けたら、別のターミナルで C# 送信側を起動します。

```powershell
cd pc/CardputerAdvWifiSpeaker
dotnet restore
dotnet build
dotnet run
```

PC で音声を再生すると、C# アプリが PCM16 音声を UDP 送信します。Enter キーで送信を停止します。その後、Python 側で Ctrl+C を押すと `pc/udp_received.wav` が保存されます。

VLC などで `udp_received.wav` を再生し、元の音声と比較してください。受信側の sequence warning はパケット欠損や順序の異常を示します。

## パケット形式（テスト専用）

| フィールド | サイズ | 説明 |
|---|---:|---|
| Sequence | 4 bytes | little-endian の uint32 |
| Payload | 960 bytes | 48 kHz / stereo / PCM16、5 ms 分 |

## 注意

- 送信先は現在 `127.0.0.1` 固定です。PC 内の送受信確認用です。
- このテストは UDP の欠損時再送や PLC を実装していません。
- 正式な Cardputer-Adv 向けヘッダー・送信先 IP・ポートは未確定です。
