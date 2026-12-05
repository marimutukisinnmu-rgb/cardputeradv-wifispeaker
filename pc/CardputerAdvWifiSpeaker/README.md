# CardputerAdv Wi-Fi Speaker - PC

Windows 側の音声取得・音量調節・UDP 送信アプリケーションです。

## 現在の実装

- .NET 8 Windows Forms GUI
- NAudio 2.2.1
- WASAPI ループバックによる既定再生デバイスの音声キャプチャ
- WASAPI の要求バッファ長を既定の 100 ms から 20 ms に短縮（低遅延化）
- GUI の音量スライダー（0〜100%、送信中にリアルタイム変更）
- Float32 音声に音量ゲインを適用し、Signed PCM 16-bit に変換
- PCM16 音声を UDP で送信
- 送信先の既定値は `192.168.4.1:5005`（Cardputer-Adv の AP）
- 5 ms ごとの音声ペイロード（960 bytes）
- テスト用ヘッダーは 4-byte little-endian sequence number

この UDP テストのパケット形式は動作確認専用です。Cardputer-Adv 用の正式な通信プロトコルではありません。正式仕様は `../../docs/protocol.md` で別途設計します。

現在の送信テストは、入力が 48 kHz / 2 チャンネル / IEEE Float32 であることを前提にしています。異なる形式の場合は送信を開始できません。

## 必要環境

- Windows
- .NET 8 SDK
- Cardputer-Adv の AP に接続できる Wi-Fi

## Cardputer-Adv へ送信

1. Cardputer-Adv に AP モードのファームウェアを書き込む。
2. Cardputer-Adv が表示する SSID に PC を接続する（初期値は `CardputerSpeaker`）。
3. このディレクトリでアプリを起動する。

```powershell
cd pc/CardputerAdvWifiSpeaker
dotnet restore
dotnet build
dotnet run
```

既定の送信先は `192.168.4.1:5005` です。IP アドレスやポートを変更する場合は引数で指定できます。

```powershell
dotnet run -- 192.168.4.1 5005
```

GUI の「Start sending」で送信開始、「Stop」で停止します。Volume スライダーは送信中でも変更でき、0% は無音、100% は標準音量です。初期実装では100%を超える増幅は行いません。

## パケット形式（テスト専用）

| フィールド | サイズ | 説明 |
|---|---:|---|
| Sequence | 4 bytes | little-endian の uint32 |
| Payload | 960 bytes | 48 kHz / stereo / PCM16、5 ms 分 |

## 注意

- PC を Cardputer-Adv の AP に接続してから送信してください。
- キャプチャの 20 ms は要求値です。Windows のオーディオエンジンやデバイスによって実際の周期は変わる場合があります。
- このテストは UDP の欠損時再送や PLC を実装していません。
- 正式な Cardputer-Adv 向けヘッダー・ジッターバッファ等は未確定です。
