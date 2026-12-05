# CardputerAdv Wi-Fi Speaker - PC

PC 側の音声取得・送信アプリケーションです。

## 現在の実装

- .NET 8 コンソールアプリ
- NAudio 2.2.1
- WASAPI ループバックによる既定再生デバイスの音声キャプチャ
- キャプチャした音声を WAV ファイルに保存
- キャプチャ形式と取得バイト数の表示

現段階では UDP 送信、PCM 形式変換、Cardputer-Adv との接続は実装していません。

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

起動後、PC で音声を再生すると WAV ファイルへの録音が始まります。Enter キーで録音を停止します。

録音ファイルは、実行時のカレントディレクトリに `recording.wav` として保存されます。

## 次の予定

1. 保存した WAV を再生して録音結果を確認
2. 送信用 PCM 形式への変換処理を追加
3. UDP 送信処理を追加

通信ヘッダーと音声形式は `../../docs/protocol.md` で検討中です。仕様が確定するまでは送信処理を実装しません。
