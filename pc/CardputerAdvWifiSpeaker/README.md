# CardputerAdv Wi-Fi Speaker - PC

PC 側の音声取得・変換・送信アプリケーションです。

## 現在の実装

- .NET 8 コンソールアプリ
- NAudio 2.2.1
- WASAPI ループバックによる既定再生デバイスの音声キャプチャ
- IEEE Float32 音声を Signed PCM 16-bit に変換
- 変換した音声を WAV ファイルに保存
- 入出力形式と取得・変換バイト数の表示

現在の変換テストは、入力が 48 kHz / 2 チャンネル / IEEE Float32 であることを前提にしています。異なる形式の場合は録音を開始せず、エラーを表示します。

出力形式は 48 kHz / 2 チャンネル / Signed PCM 16-bit (little-endian) です。

現段階では UDP 送信、Cardputer-Adv との接続は実装していません。

## 必要環境

- Windows
- .NET 8 SDK

## ビルド・実行

このディレクトリで実行します。

```powershell
dotnet restore
dotnet build
dotnet run
```

起動後、PC で音声を再生すると PCM16 WAV ファイルへの録音が始まります。Enter キーで録音を停止します。

録音ファイルは、実行時のカレントディレクトリに `recording_pcm16.wav` として保存されます。VLC などで再生し、音声が正常であることを確認してください。

## 次の予定

1. PCM16 WAV の再生確認
2. UDP パケット仕様の確定
3. UDP 送信処理を追加

通信ヘッダーとパケット単位の音声データ形式は `../../docs/protocol.md` で検討中です。仕様が確定するまでは送信処理を実装しません。
