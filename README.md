# CardputerAdv Wi-Fi Speaker

M5Cardputer-Adv を Wi-Fi 経由で PC の音声を再生するスピーカーにするプロジェクトです。

> 開発初期段階です。仕様・対応環境・ピン設定などは今後検証して確定します。

## 構成

- `pc/` — PC 側の音声取得・送信ソフトウェア
- `fc/cardputeradvwifispeaker/` — Cardputer-Adv 側のファームウェア
- `docs/` — 設計資料・通信仕様

## ネットワーク構成

Cardputer-Adv 自身が Wi-Fi アクセスポイント（AP）になります。PC はその Wi-Fi に直接接続し、音声を UDP で送信します。家庭用ルーターやインターネット接続は不要です。

初期設定：

- SSID: `CardputerSpeaker`
- AP IP: `192.168.4.1`
- UDP port: `5005`

SSID・パスワードは `fc/cardputeradvwifispeaker/include/config.h` で設定します。

## 目標

- PC のシステム音声をリアルタイムに取得する
- Wi-Fi / UDP で音声データを送信する
- Cardputer-Adv で受信してスピーカーから再生する
- パケット欠損時は PLC (Packet Loss Concealment) で音声を補完する

## 開発状況

まだ初期セットアップ段階です。実装状況は各ディレクトリの README を参照してください。
