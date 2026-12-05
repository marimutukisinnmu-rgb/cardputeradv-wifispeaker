# PC Sender

PC 側の音声取得・UDP 送信ソフトウェアを配置します。

## 現在の実装

- `CardputerAdvWifiSpeaker/` — .NET 8 + NAudio による WASAPI ループバック取得テスト

## 予定する処理

1. PC のシステム音声を取得する
2. 送信用 PCM 形式へ変換する
3. 通信パケットにまとめる
4. Cardputer-Adv に UDP で送信する

UDP のヘッダーと音声形式は `../docs/protocol.md` で検討中です。仕様が確定するまでは送信処理を実装しません。
