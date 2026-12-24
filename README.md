# B251 Auto Refresh

[日本語](#日本語) · [English](#english) · v1.2 · Windows

## 日本語

Bigme B251 でスクロールやポインターの移動中は **Video**、画面が静止したら **Image** に自動で切り替える非公式の Windows アプリです。USB 経由でモード変更命令を送ります。ファームウェアの書き換えは行いません。

### ビルドと起動

64 ビット版 Windows、Windows PowerShell、.NET Framework 4.x 付属の C# コンパイラが必要です。リポジトリをダウンロードして展開し、プロジェクトのフォルダーで PowerShell を開いて実行します。

```powershell
.\build.ps1
.\B251.exe
```

ビルド時に画面変化、ポインター移動、静止時間、送信データのテストを実行します。テストにモニターは不要です。再ビルドする際は先にアプリを終了してください。

### 使い方

1. B251 の映像入力と USB データ接続を確認し、Bigme の純正ツールを終了します。
2. 「言語 / Language」で日本語または English を選びます。選択は次回起動時に復元されます。
3. 対象画面を確認します。DS-DP と表示される場合があります。複数の画面がある場合は解像度と位置も確認してください。
4. 「判定テスト」を押し、対象画面上でマウスを動かしてから止めます。USB に送信せず、表示が Video から Image に戻ることを確認できます。
5. 「停止」を押し、B251 の USB 制御ポートを確認して「自動切替を開始」を押します。最小化しても動作します。停止後は最後のモードを維持します。

| 設定 | 初期値 | 調整方法 |
| --- | --- | --- |
| 静止時間 | 800 ms | 短い停止で頻繁に切り替わる場合は長くします。 |
| 変化点数 | 18 | 320 × 180 に縮小した画面で変化を数えます。小さな動きを拾うには値を下げます。ポインター移動は別に判定します。 |
| Anti-Shake | オフ | 対応機でのみ Video の手ぶれ抑制オプションを使います。 |

**制限事項**　「送信済み」は PC 側での送信完了を示します。モニター側の応答や静止画の全面再描画は確認しません。USB ポートが表示されない場合は、データ通信対応のケーブルで接続し直し、アプリを再起動してください。画面構成を変更した場合も再起動が必要です。

画面のサンプルはメモリ内で比較し、保存・外部送信しません。言語設定は `%LOCALAPPDATA%\B251AutoRefresh\language.txt` に保存します。

## English

An unofficial Windows utility for the Bigme B251. It requests **Video** mode while you scroll or move the pointer and **Image** mode when the display settles. It sends mode commands over USB without flashing firmware.

### Build and run

Use 64-bit Windows with Windows PowerShell and the C# compiler included with .NET Framework 4.x. Download and extract the repository, then open PowerShell in the project folder.

```powershell
.\build.ps1
.\B251.exe
```

The build runs offline tests for screen changes, pointer movement, idle timing and command bytes. No monitor is required for these tests. Close the app before rebuilding.

### Quick start

1. Connect video and USB data to the B251. Close the official Bigme utility.
2. Choose English or 日本語 under **言語 / Language**. The app remembers your choice.
3. Check the selected display. It may appear as **DS-DP**. Use the resolution and position to distinguish monitors.
4. Click **Test detection**. Move the pointer across the selected display, then stop. The status should change from Video back to Image without sending USB commands.
5. Click **Stop**, verify the B251 USB port and click **Start auto switching**. You can minimize the window. Stopping leaves the last mode active.

| Setting | Default | How to tune it |
| --- | --- | --- |
| Idle time | 800 ms | Increase it if brief pauses trigger too many switches. |
| Changed pixels | 18 | Lower it to detect smaller changes in the 320 × 180 sample. Pointer movement is tracked separately. |
| Anti-Shake | Off | Enable this Video mode option only on supported devices. |

**Limitations** — Sent means the PC wrote the command. The app does not verify that the monitor accepted it or redrew the entire static image. If the port is missing, reconnect with a USB data cable and restart the app. Restart after changing the display layout as well.

Screen samples are compared in memory and never saved or uploaded. The language preference is stored in `%LOCALAPPDATA%\B251AutoRefresh\language.txt`.
