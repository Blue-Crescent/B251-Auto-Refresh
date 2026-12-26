# B251 Auto Refresh

[日本語](#日本語) · [English](#english) · v1.9.3 · Windows

[解析結果](#解析結果) · [Reverse engineering](#reverse-engineering)

## 日本語

通常起動時は DS-DP が1台だけなら USB を待たず DDC/CI で電源オン（D6=01）を送信します。未検出または送信失敗時は約2秒間隔で約30秒間再試行します。電源オフ時に Windows から消える機器は復帰できない場合があります。--manual では送信しません。

Bigme B251 でスクロールやポインターの移動中は **Video**、画面が静止したら **Image** に自動で切り替える非公式の Windows アプリです。USB 経由でモード変更命令を送ります。ファームウェアの書き換えは行いません。

### 実行ファイルで起動

[B251.exe v1.9.3 をダウンロード](https://github.com/Blue-Crescent/B251-Auto-Refresh/raw/refs/heads/main/dist/B251.exe)し、純正ツールと旧版を終了してから起動します。対象画面と USB ポートが各1つなら、起動時に自動切替を開始します。送信せずに開くには PowerShell で `.\B251.exe --manual` を実行してください。下記のビルドは任意です。

### ビルドと起動

64 ビット版 Windows、Windows PowerShell、.NET Framework 4.x 付属の C# コンパイラが必要です。リポジトリをダウンロードして展開し、プロジェクトのフォルダーで PowerShell を開いて実行します。

```powershell
.\build.ps1
.\B251.exe
```

ビルド時に画面変化、ポインター移動、静止時間、送信データのテストを実行します。テストにモニターは不要です。再ビルドする際は先にアプリを終了してください。

### 使い方

1. B251 の映像と USB データケーブルを接続し、純正ツールを終了してからアプリを開きます。
2. 対象画面（DS-DP）と対応する USB ポートが各1つなら、起動時に自動切替が始まります。特定できない場合は接続を確認し、画面とポートを選んで「自動切替を開始」を押します。
3. 「停止」で切替を止めると最後のモードを維持します。トレイからの復元では停止状態を維持し、完全終了後の次回起動では再び自動で開始します。
4. 起動時に送信せずに試すには、PowerShell から `.\B251.exe --manual` で開き、「判定テスト」を押します。対象画面でポインターを動かして止め、Video から Image に戻ることを確認してください。
5. 「言語 / Language」で日本語または English を選べます。選択は次回起動時に復元されます。

**判定テストの範囲**　このウィンドウからは Image／Video の切替命令を送りません。電源ボタンとトレイ終了時の電源オフ設定は有効です。別のプロセスで自動切替が動いている場合は、トレイからその画面を開いて「停止」を押してからテストしてください。

| 設定 | 初期値 | 調整方法 |
| --- | --- | --- |
| 静止時間 | 800 ms | 短い停止で頻繁に切り替わる場合は長くします。 |
| 変化点数 | 18 | 320 × 180 に縮小した画面で変化を数えます。小さな動きを拾うには値を下げます。ポインター移動は別に判定します。 |
| Anti-Shake | オフ | 対応機でのみ Video の手ぶれ抑制オプションを使います。 |

### 後から接続する場合

通常起動時に B251 や USB が未接続なら、約2秒ごとに再検出します。画面構成の変更後も DS-DP と制御ポートが各1つになると自動切替を再開します。手動停止中や `--manual` 起動時には再検出だけを行います。

### スタートメニューのシャットダウンで DPM オフ

初期設定はオンです。通常画面の下部で変更でき、トレイ常駐中も動作します。Windows のスタート → 電源 →「シャットダウン」でマウスの左ボタンを押した時点で、選択中の B251 に DDC/CI の D6=04 を送信します。トレイ終了時の設定とは独立しています。

マウスを合わせただけの場合、再起動、ロック、スリープ、更新を伴う操作、キーボード操作は対象外です。事前に項目を認識するため、素早いクリックを見逃すことがあります。Windows の処理は保留せず、消灯が暗転に間に合う保証はありません。押した後でクリックや終了を取り消しても自動復帰しません。ログの識別名は `shutdown-click` です。

### タスクトレイに常駐

最小化、×、Alt+F4 でタスクトレイに格納します。実行中の自動切替は継続します。待機中は自動的に開始しません。水色のモニターアイコンが見当たらない場合は、タスクバーの「隠れているインジケーター」を開いてください。

- アイコンにマウスを合わせると現在の状態を確認できます。
- ダブルクリック、または右クリック →「開く」で画面を戻します。
- 完全に終了するには右クリック →「終了」を選びます。再ビルド前にもこの操作が必要です。

### 電源操作の引数

次の引数は1回につき1つ指定します。ウィンドウを開かずに処理して終了します。自動切替の開始やトレイ終了時の追加送信はありません。

| コマンド | 動作 |
| --- | --- |
| `.\B251.exe --power-on` | B251 に D6=01 を1回送信 |
| `.\B251.exe --power-off` | B251 に D6=04 を1回送信 |
| `.\B251.exe --enable-power-off-on-exit` | トレイ終了時の電源オフを有効にして保存 |
| `.\B251.exe --disable-power-off-on-exit` | 同設定を無効にして保存 |

下の2つは設定のみを変更します。起動中の v1.9.3 は約1秒でチェック状態を反映し、トレイ終了時にも再確認します。Windows 終了時の設定には影響しません。PowerShell で終了コードを取得する例です。

```powershell
(Start-Process .\B251.exe -ArgumentList '--power-on' -Wait -PassThru).ExitCode
```

終了コードは 0 が送信または保存成功、1 が失敗、2 が引数エラーです。消灯中に DS-DP が検出できない場合は本体の電源ボタンを使ってください。

### アプリ終了時の電源オフ（テスト版）

「B251 の電源を今すぐオンにする」（D6=01）または「B251 の電源を今すぐオフにする」（D6=04）を押すと、チェックの有無にかかわらず、選択した DS-DP に対応する電源命令を1回送ります。消灯中に DDC/CI 通信が切れると、電源オンには本体ボタンが必要です。アプリは終了しません。ログには manual と記録されます。

DS-DP を選択して「トレイの『終了』で B251 をオフにする」をオンにします。v1.5 の電源設定を引き継ぎます。最小化または × で格納し、トレイアイコンを右クリックして「終了」を選ぶと、対応画面を一意に特定できた場合に限り DDC/CI で VCP 0xD6 に 0x04 を一度送ります。自動切替の停止中や判定テスト中も有効です。

クリックの検出漏れに備え、シャットダウン項目を指してから900 ms以内の終了通知でも未送信時に限り送信を試みます。通知単独では再起動と区別できず、この短時間に別経路で終了・再起動した場合も消灯する可能性があります。試行記録は `%LOCALAPPDATA%\B251AutoRefresh\language.shutdown.log` に追記します。API の成功は画面の消灯確認を意味しません。

**制限事項**　「送信済み」は PC 側での送信完了を示します。モニター側の応答や静止画の全面再描画は確認しません。USB ポートが表示されない場合は、データ通信対応のケーブルで接続し直してください。

画面のサンプルはメモリ内で比較し、保存・外部送信しません。言語設定は `%LOCALAPPDATA%\B251AutoRefresh\language.txt` に保存します。

## 解析結果

**Image モードへの切替と全画面リフレッシュは別の操作です。** PC からモードを指定する USB 命令は確認できました。全画面更新だけを行う USB または DDC/CI 命令は未確認です。

### 推定ハードウェア構成

BIGME MONITOR TOOLS V1.1.3 の同梱データと、B251 1台の Windows 上の認識情報を照合しました。図は推定した役割とデータの流れを示します。基板配線や実機のファームウェア版は未確認です。

```text
PC ── HDMI / DP ──► R2 ──► F1 ──► E Ink
PC ── DDC/CI ────► R2     ▲
PC ── USB ───────► S4 ────┘
Keys / IR ───────► S4 ◄──► R2
```

| 区分 | 手掛かり | 推定される役割 |
| --- | --- | --- |
| R2 | RL6193 Project M1.3、8051系の命令列 | 映像入力、OSD、DDC/CI |
| S4 | USB MONITOR M1.1.1、純正ツールでは STM32 と表記 | USB 通信、本体キー、赤外線受信、内部命令の中継。正確な MCU 型番は未確認 |
| F1 | Lattice LFE5UM-85F-8CABGA381、設計名 xrz_e163_xrz_monitor.ncd | 映像処理と電子ペーパーの駆動制御 |
| W3 | EC253TT1C1、25C を含む AWF データ | パネル駆動波形。独立したチップを表すものではありません |

### DDC/CI の調査

実機の DS-DP（RTK01BF）は MCCS 2.2 を報告しました。PowerDisplay の応答と R2 内の対応機能文字列は一致しました。対応一覧は機能の申告であり、各コードの動作を実測したものではありません。

| VCP (hex) | 実機が申告した機能（抜粋） |
| --- | --- |
| `10 / 12` | 輝度 / コントラスト |
| `14 / 60` | 色温度 / 入力切替 |
| `87 / CA / CC` | シャープネス / OSD 制御 / 言語 |
| `D6` | 電源。01 オン、04 DPM オフ、05 ハードオフ |
| `FD / FF` | メーカー独自。通常の Get / Set に専用分岐なし |

| VCP (hex) | 推定キー（非公開） | R2 offset | 0xE64E |
| --- | --- | --- | --- |
| `E4` | MENU | `0xa462b` | 0 |
| `E5` | RIGHT | `0xa4636` | 1 |
| `E6` | LEFT | `0xa4642` | 2 |
| `E7` | EXIT | `0xa464e` | 3 |

**非公開キーの推定根拠**　R2 の Set VCP 処理は下位バイトが 1 の場合、内部変数 `0xE64E` に 0～3 を格納します。本体キー処理の同じ変数への書き込みと S4 のキー名から対応を推定しました。実機では未送信です。OSD の状態で動作が変わる可能性があります。

R2 のファイル先頭からのオフセットと分岐一覧（16進数）。分岐数には共通処理や何もせず戻る項目も含みます。

```text
Set VCP @ 0xA40A4 (29)
02 04 05 06 08 0C 0E 10 12 14 16 18 1A 20 30 52 60 62 6C 6E 70 87 CA CC D6 E4 E5 E6 E7
Get VCP @ 0xA6170 (35)
02 04 05 06 08 0B 0C 10 12 14 16 18 1A 1E 20 30 52 60 62 6C 6E 70 7E 87 AC AE B2 B6 C6 C8 C9 CA CC D6 DF
Key masks @ 0x4C854 (11)
02 04 08 10 82 88 8C 93 97 98 9C
```

### USB と本体の全画面更新

調査機の USB 名は MEGAHUNT VCPHID、VID/PID は `0483:5750`。仮想 COM 番号は環境によって変わります。純正ツールの送信処理は 115200 bps、8N1 です。最後のバイトは第3～5バイトの XOR です。

| Mode | USB TX (hex) |
| --- | --- |
| Image | `A0 B0 A2 02 02 A2` |
| Video | `A0 B0 A2 02 03 A3` |
| Video + Anti-Shake | `A0 B0 A2 02 83 23` |

S4 の本体更新キーと音声の `action:fullBrush` は、内部で `C0 E0 01 05 04` を組み立てます。**これは機器内部のデータです。COM ポートに直接送らないでください。** USB の `0xA6` 処理は更新前にフラッシュの消去・書き込みを伴うとみられるため、定期更新には使用しません。

赤外線の受信処理には15種類のコードがあります。例として `0x98`、`0x93`、`0x82` の内部名はそれぞれ IR_FNTDOWN、IR_FNTONOFF、IR_FNTUP です。実際のリモコンの更新ボタンとの対応は未測定です。これらは VCP コードとは別です。

## English

Normal startup sends DDC/CI Power On (D6=01) to a unique DS-DP without waiting for USB. Detection or transmission failures retry every two seconds for about 30 seconds. Displays that disappear from Windows when off may require manual wake. --manual skips startup power-on.

An unofficial Windows utility for the Bigme B251. It requests **Video** mode while you scroll or move the pointer and **Image** mode when the display settles. It sends mode commands over USB without flashing firmware.

### Run the prebuilt app

[Download B251.exe v1.9.3](https://github.com/Blue-Crescent/B251-Auto-Refresh/raw/refs/heads/main/dist/B251.exe). Close the vendor utility and any older copy before launching. Switching starts automatically if one matching display and USB port are detected. To open without sending mode commands, run `.\B251.exe --manual` in PowerShell. Building from source is optional.

### Build and run

Use 64-bit Windows with Windows PowerShell and the C# compiler included with .NET Framework 4.x. Download and extract the repository, then open PowerShell in the project folder.

```powershell
.\build.ps1
.\B251.exe
```

The build runs offline tests for screen changes, pointer movement, idle timing and command bytes. No monitor is required for these tests. Close the app before rebuilding.

### Quick start

1. Connect video and USB data to the B251. Close the official Bigme utility before opening the app.
2. Switching starts automatically when the app detects one matching display (DS-DP) and one compatible USB port. Otherwise check the connections, select the display and port, and click **Start auto switching**.
3. **Stop** leaves the last mode active. Restoring the window from the tray keeps switching stopped. Exiting and relaunching starts it again.
4. For a test without mode commands at launch, run `.\B251.exe --manual` in PowerShell and click **Test detection**. Move the pointer on the target display and stop to see Video return to Image.
5. Choose English or 日本語 under **言語 / Language**. The app remembers your choice.

**Test detection** suppresses Image and Video commands from this instance only. The power buttons and the power-off setting for tray Exit remain active. If another instance is switching modes, open it from the tray and click **Stop** before testing.

| Setting | Default | How to tune it |
| --- | --- | --- |
| Idle time | 800 ms | Increase it if brief pauses trigger too many switches. |
| Changed pixels | 18 | Lower it to detect smaller changes in the 320 × 180 sample. Pointer movement is tracked separately. |
| Anti-Shake | Off | Enable this Video mode option only on supported devices. |

### Connecting later

Normal startup retries detection every two seconds while waiting for the display or USB port. After a layout change, switching resumes when a single DS-DP and control port are available. Manual stop and `--manual` keep switching off while discovery continues.

### DPM off on Start menu shutdown

Enabled by default. The checkbox at the bottom of the app is independent of the tray Exit setting and remains active in the tray. Pressing the left mouse button on the recognized **Shut down** item under Start → Power queues DDC/CI D6=04 for the selected B251.

Hover, restart, lock, sleep, update options and keyboard actions do not trigger this feature. Very fast clicks can be missed. The app does not delay Windows shutdown, so the display may blank first. Canceling the click or shutdown does not wake the display. Look for `shutdown-click` in the power log.

### System tray

Minimize, close the window or press Alt+F4 to move the app to the system tray. Active switching continues. An idle app stays idle. Look for the turquoise monitor in the hidden icons menu if needed.

- Hover over the icon to check the current status.
- Double-click it or right-click and choose **Open** to restore the window.
- Right-click and choose **Exit** to quit completely, including before rebuilding.

### Power command line

Use one option per invocation. These commands exit without opening a window, starting auto switching or triggering an extra tray-exit command.

| Command | Action |
| --- | --- |
| `.\B251.exe --power-on` | Send D6=01 once |
| `.\B251.exe --power-off` | Send D6=04 once |
| `.\B251.exe --enable-power-off-on-exit` | Save the tray Exit checkbox as enabled |
| `.\B251.exe --disable-power-off-on-exit` | Save the tray Exit checkbox as disabled |

The last two commands only save the preference. A running v1.9.3 instance synchronizes it within about one second and checks it again on tray Exit. Windows shutdown behavior is unchanged. To wait for the exit code in PowerShell, use the following command.

```powershell
(Start-Process .\B251.exe -ArgumentList '--power-on' -Wait -PassThru).ExitCode
```

Exit codes are 0 for a successful API call or save, 1 for failure and 2 for invalid arguments. If DS-DP disappears while powered off, use the physical power button.

### Power off on app exit (test build)

**Turn on B251 now** (D6=01) and **Turn off B251 now** (D6=04) each send one power command to the selected DS-DP without closing the app, even when the checkbox is clear. The log records this as manual. If DDC/CI becomes unavailable while off, use the physical power button.

Select DS-DP and enable **Turn off B251 on tray menu Exit**. This inherits the v1.5 power preference. Minimize or close the window, then right-click the tray icon and choose **Exit**. If a single matching display is selected, the app writes 0x04 to VCP 0xD6 once, even when automatic switching is stopped or in test mode.

As a fallback, a session shutdown request within 900 ms of pointing at Shut down can trigger an unsent command. Windows cannot distinguish a restart in that notification, so a restart by another route during this interval may also turn off the display. Attempts are logged to `%LOCALAPPDATA%\B251AutoRefresh\language.shutdown.log`. API success does not confirm physical power-off.

**Limitations** — Sent means the PC wrote the command. The app does not verify that the monitor accepted it or redrew the entire static image. If the port is missing, reconnect with a USB data cable.

Screen samples are compared in memory and never saved or uploaded. The language preference is stored in `%LOCALAPPDATA%\B251AutoRefresh\language.txt`.

## Reverse engineering

**Selecting Image mode and triggering a full panel refresh are separate operations.** The USB mode commands are known. We have not confirmed a USB or DDC/CI command that performs only a full refresh.

### Inferred hardware layout

This model combines data embedded in BIGME MONITOR TOOLS V1.1.3 with Windows observations from one B251. The arrows show inferred data flow. Board wiring and installed firmware revisions remain unverified.

```text
PC ── HDMI / DP ──► R2 ──► F1 ──► E Ink
PC ── DDC/CI ────► R2     ▲
PC ── USB ───────► S4 ────┘
Keys / IR ───────► S4 ◄──► R2
```

| Component | Evidence | Likely role |
| --- | --- | --- |
| R2 | RL6193 Project M1.3, 8051-family instructions | Video input, OSD and DDC/CI |
| S4 | USB MONITOR M1.1.1, labeled STM32 by the utility | USB, physical keys, infrared reception and internal command routing. Exact MCU unknown |
| F1 | Lattice LFE5UM-85F-8CABGA381, xrz_e163_xrz_monitor.ncd | Image processing and e-paper drive control |
| W3 | AWF data labeled EC253TT1C1 and 25C | Panel waveform data, not a separate chip |

### DDC/CI findings

The tested DS-DP display (RTK01BF) reported MCCS 2.2. Its PowerDisplay capability string matched the one in R2. Advertised features have not all been tested.

| VCP (hex) | Selected advertised features |
| --- | --- |
| `10 / 12` | Brightness / contrast |
| `14 / 60` | Color preset / input source |
| `87 / CA / CC` | Sharpness / OSD control / language |
| `D6` | Power. 01 on, 04 DPM off, 05 hard off |
| `FD / FF` | Vendor-specific. No dedicated cases in the normal Get / Set tables |

| VCP (hex) | Inferred key (unadvertised) | R2 offset | 0xE64E |
| --- | --- | --- | --- |
| `E4` | MENU | `0xa462b` | 0 |
| `E5` | RIGHT | `0xa4636` | 1 |
| `E6` | LEFT | `0xa4642` | 2 |
| `E7` | EXIT | `0xa464e` | 3 |

**How the key mappings were inferred** — When the low byte equals 1, the four R2 Set VCP handlers store values 0 through 3 in `0xE64E`. The physical key handlers write the same values. S4 key labels suggest the mappings above. These writes have not been tested on hardware and behavior may depend on OSD state.

R2 file offsets and dispatch entries in hex. Counts include shared handlers and no-op cases.

```text
Set VCP @ 0xA40A4 (29)
02 04 05 06 08 0C 0E 10 12 14 16 18 1A 20 30 52 60 62 6C 6E 70 87 CA CC D6 E4 E5 E6 E7
Get VCP @ 0xA6170 (35)
02 04 05 06 08 0B 0C 10 12 14 16 18 1A 1E 20 30 52 60 62 6C 6E 70 7E 87 AC AE B2 B6 C6 C8 C9 CA CC D6 DF
Key masks @ 0x4C854 (11)
02 04 08 10 82 88 8C 93 97 98 9C
```

### USB and panel refresh

The tested device reports MEGAHUNT VCPHID, VID/PID `0483:5750`. Windows assigns the COM number. The vendor utility uses 115200 bps, 8N1. The last byte is the XOR of bytes 3 through 5, counting from 1.

| Mode | USB TX (hex) |
| --- | --- |
| Image | `A0 B0 A2 02 02 A2` |
| Video | `A0 B0 A2 02 03 A3` |
| Video + Anti-Shake | `A0 B0 A2 02 83 23` |

The S4 refresh button and voice `action:fullBrush` paths construct `C0 E0 01 05 04` internally. **Do not send this internal frame directly to the COM port.** The USB `0xA6` handler appears to erase and rewrite flash before refreshing, so it is unsuitable for recurring refreshes.

The IR decoder recognizes 15 codes. For example, it labels `0x98`, `0x93` and `0x82` as IR_FNTDOWN, IR_FNTONOFF and IR_FNTUP. The physical remote's refresh key has not been measured. IR codes and VCP codes are separate.
