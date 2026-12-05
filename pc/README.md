# PC Sender and UDP Test

PC 側の音声取得・音量調節・UDP 送信アプリと、Python による UDP 受信テストを配置します。

## 構成

- `CardputerAdvWifiSpeaker/` — .NET 8 Windows Forms + NAudio による WASAPI 音声取得、リアルタイム音量調節、PCM16変換、UDP送信
- `udp_receiver.py` — Python 標準ライブラリによる UDP 受信・WAV 保存テスト

## Cardputer-Adv への送信

1. Cardputer-Adv の AP に PC を接続する。
2. `CardputerAdvWifiSpeaker/` で次を実行する。

```powershell
cd pc/CardputerAdvWifiSpeaker
dotnet restore
dotnet run
```

GUI の Start sending / Stop で送信を制御し、Volume スライダーで送信中の音量を0〜100%に調整します。既定の宛先は `192.168.4.1:5005` です。

## UDP ループバックテスト

Python receiver は旧来のローカル UDP テスト用です。現在の GUI sender の既定宛先は Cardputer-Adv の AP なので、ループバックテストを行う場合は送信先引数を `127.0.0.1` に変更してください。

ターミナル 1:

```powershell
cd pc
python udp_receiver.py
```

ターミナル 2:

```powershell
cd pc/CardputerAdvWifiSpeaker
dotnet run -- 127.0.0.1 5005
```

C# 側の GUI で送信開始し、Python 側は Ctrl+C で停止して `udp_received.wav` を保存します。これはテスト用パケット形式であり、正式な通信仕様ではありません。
