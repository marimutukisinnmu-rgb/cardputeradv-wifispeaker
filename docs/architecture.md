# System Architecture

## 概要

PC で取得した音声を Wi-Fi 経由で Cardputer-Adv に送り、受信側で再生する構成を想定します。

```text
PC
  └─ Audio Capture
       └─ Packetizer
            └─ UDP / Wi-Fi
                 ↓
Cardputer-Adv
  └─ UDP Receiver
       └─ Packet Validation
            └─ Jitter Buffer
                 └─ PLC
                      └─ Audio Output
```

## PC 側

- システム音声の取得方式: 未確定
- 音声形式・サンプルレート: 未確定
- UDP パケット生成・送信

## Cardputer-Adv 側

- UDP パケット受信
- シーケンス番号などを使ったパケット管理
- ジッタバッファ
- 欠損時の PLC
- オーディオ出力

## 未確定・要検証

- PC 側の実装言語・音声キャプチャ API
- Wi-Fi 接続方式とポート番号
- 音声フォーマット、パケット間隔、ヘッダー
- 実機のオーディオ出力設定・ピン割り当て
- バッファ量と PLC アルゴリズム

この文書は初期案です。実機・実装で確認した内容に合わせて更新します。
