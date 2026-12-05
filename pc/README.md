# PC Sender and UDP Test

PC 側の音声取得・UDP 送信テストと、Python による UDP 受信テストを配置します。

## 構成

- `CardputerAdvWifiSpeaker/` — .NET 8 + NAudio による WASAPI 音声取得、PCM16 変換、UDP 送信テスト
- `udp_receiver.py` — Python 標準ライブラリによる UDP 受信・WAV 保存テスト

## UDP ループバックテスト

ターミナル 1:

```powershell
cd pc
python udp_receiver.py
```

ターミナル 2:

```powershell
cd pc/CardputerAdvWifiSpeaker
dotnet run
```

PC の音声を再生すると、C# から Python へ UDP で送信します。C# 側は Enter キーで停止し、Python 側は Ctrl+C で停止して `udp_received.wav` を保存します。

このテストは同一 PC 内の `127.0.0.1:5005` を使います。テスト用パケット形式は正式な Cardputer-Adv 通信仕様ではありません。
