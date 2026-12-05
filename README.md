# CardputerAdv Wi-Fi Speaker

M5Cardputer-Adv を Wi-Fi 経由で PC の音声を再生するスピーカーにするプロジェクトです。

> 開発初期段階です。仕様・対応環境・ピン設定などは今後検証して確定します。

## 構成

- `pc/` — PC 側の音声取得・送信ソフトウェア
- `fc/cardputeradv-wifispeaker/` — Cardputer-Adv 側のファームウェア
- `docs/` — 設計資料・通信仕様

## 目標

- PC のシステム音声をリアルタイムに取得する
- Wi-Fi / UDP で音声データを送信する
- Cardputer-Adv で受信してスピーカーから再生する
- パケット欠損時は PLC (Packet Loss Concealment) で音声を補完する

## 開発状況

まだ初期セットアップ段階です。実装状況は各ディレクトリの README を参照してください。
