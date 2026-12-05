# AI Multi Browser

![AI Multi Browser — 複数AIを、ひとつのブラウザに。](docs/images/thumbnail.png)

ChatGPT・Claude・Gemini の複数アカウントを、タブで切り替えながら使える Windows 向けの軽量ブラウザです。

アカウントごとにログイン状態（Cookie・ストレージ）を分けて保存するため、ログアウトとログインを繰り返さずに、仕事用・個人用などのアカウントや、別々のサービスを並べて使えます。

> [!NOTE]
> このアプリは個人が開発した非公式のアプリです。OpenAI・Anthropic・Google とは関係がなく、各社が提供・保証するものではありません。ChatGPT は OpenAI の、Claude は Anthropic の、Gemini は Google の商標です。

## 特長

- **複数アカウント**：1タブ＝1アカウント。アカウントごとにログイン状態を分けて保存し、再起動後も引き継ぎます。
- **すばやい切り替え**：一度開いたタブは再読み込みせずに切り替わります。表示していないタブでも回答の生成は続きます。
- **複数ウィンドウ**：タブを別のウィンドウに移して並べて使えます。ウィンドウの位置・サイズ・開いていたタブは次回起動時に復元します。
- **ChatGPT・Claude・Gemini に対応**：アカウントを追加するときに、使うサービスを選べます。
- **AI チャット専用**：アドレスバーや戻る・進むボタンはありません。各サービスとログインに必要なサイト以外へのリンクは、Windows の既定のブラウザで開きます。
- **公式サイトをそのまま表示**：各サービスの Web サイトを改変しません。ログインは公式のログイン画面で行い、アプリがパスワードを読み取ったり保存したりすることはありません。
- **広い表示領域**：タイトルバーをなくし、タブバーと一体にしています。各サービスの画面を縦に広く使えます。
- **ひと目で分かるタブ**：タブの丸印はサービスの色（ChatGPT は緑、Claude はオレンジ系、Gemini は青）で、名前の横にサービス名も表示します。タブ名はアカウント名とは別に付けられます。

## スクリーンショット

ChatGPT・Claude・Gemini のタブを開いた画面です（ログイン前）。

![ChatGPT の複数アカウントと Claude・Gemini のタブを開いた AI Multi Browser の画面](docs/images/screenshot.jpg)

## 動作環境

- Windows 11（64bit）。Windows 10（64bit）でも動作しますが、主な動作確認は Windows 11 で行っています。
- [Microsoft Edge WebView2 ランタイム](https://developer.microsoft.com/microsoft-edge/webview2/)（Windows 11 には標準で入っています）
- .NET ランタイムのインストールは不要です。

## ダウンロード

[Releases](../../releases) から、次のどちらかをダウンロードしてください。

| 種類 | ファイル | 説明 |
|---|---|---|
| インストーラー版 | `AIMultiBrowser-Setup-1.0.0.exe` | スタートメニューへの登録とアンインストールに対応しています。インストールに管理者権限は不要です。 |
| 単一ファイル版 | `AIMultiBrowser.exe` | インストール不要です。好きな場所に置いて、そのまま起動できます。 |

> [!TIP]
> 署名のないアプリのため、初回起動時に Windows SmartScreen の警告が表示されることがあります。その場合は「詳細情報」→「実行」を選んでください。

## 使い方

1. 初めて起動すると、ChatGPT のアカウント「メイン」が作られ、ChatGPT の画面が表示されます。いつもどおりログインしてください。
2. 別のアカウントや別のサービスを使うときは、タブバーの **＋** →「新しいアカウントを追加」を選びます。サービス（ChatGPT / Claude / Gemini）と名前を指定すると、そのサービスの画面が表示されるので、ログインします。
3. タブをクリックすると、アカウントを切り替えられます。

| 操作 | 内容 |
|---|---|
| ＋ボタン | 登録済みのアカウントを開く／新しいアカウントを追加する |
| 歯車ボタン | 設定画面を開く（アカウント管理・起動時の表示・GPU・すべてのデータを削除・バージョンとライセンス情報） |
| タブバーの空いている所 | ドラッグでウィンドウを移動、ダブルクリックで最大化・元に戻す |
| －／□／×ボタン | 最小化／最大化・元に戻す／ウィンドウを閉じる |
| タブの右クリック | タブ名の変更・元に戻す、アカウント名の変更、新しいウィンドウで開く、再読み込み、閉じる、アカウントの削除 |
| タブのドラッグ | タブの並び替え |
| タブの中クリック | タブを閉じる |
| F5 / Ctrl+R | 再読み込み |
| Ctrl+Tab / Ctrl+Shift+Tab | タブの切り替え |

タブを閉じても、アカウントとログイン状態は残ります。アカウントを消すときは、タブの右クリックメニューか設定画面から「削除」を選んでください。

## データとプライバシー

データはすべて、使っているパソコンの次のフォルダーに保存します。アプリが独自にデータを外部へ送信することはありません（各サービスとの通信は、通常のブラウザで使う場合と同じです）。

```text
%LOCALAPPDATA%\AIMultiBrowser\
├── config    設定（アカウント名・サービス・ウィンドウの状態など）
├── webview   アカウントごとのログイン状態・Cookie・キャッシュ
└── logs      動作ログ（14日分）
```

- ログには起動・終了・エラーなどの動作記録だけを残します。会話の内容や、開いたページのアドレス（会話 ID を含む部分）は記録しません。
- 設定画面の「すべてのデータを削除」で、全アカウントのログイン状態・Cookie・キャッシュ・設定・ログを削除して、初期状態に戻せます。
- インストーラー版をアンインストールするときは、これらのデータも削除するかを選べます。単一ファイル版を使わなくなったときは、EXE ファイルを削除する前に「すべてのデータを削除」を実行してください。

## 既知の制限

- Google アカウントでのログインは、Google 側の制限により埋め込みブラウザでは拒否されることがあります。その場合は、メールアドレスなど別の方法でログインしてください。
- 各サービスの Web サイトの仕様変更により、ログインや一部の機能が使えなくなることがあります。
- Gemini は Google アカウントでのログインが必須です。上記の Google 側の制限によりログインできない場合があります。
- Claude のメールアドレスでのログインでは、メールのリンクが既定のブラウザで開くため、アプリ内ではログインが完了しません。その場合は、確認コードの入力に対応していればコードでログインするか、Google アカウントでログインしてください。
- アカウントのサービスは追加時に選びます。後から変えることはできません。

## ビルド方法

必要なもの：[.NET 10 SDK](https://dotnet.microsoft.com/download)、WebView2 ランタイム

```powershell
dotnet run --project src\AIMultiBrowser
```

`--devtools` を付けて起動すると、F12 で開発者ツールを開けます。

### 配布用ファイルの作成

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

- `publish\app\AIMultiBrowser.exe`（単一ファイル版）を作成します。
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) が入っていれば、`publish\AIMultiBrowser-Setup-<バージョン>.exe`（インストーラー版）も作成します。Inno Setup は `winget install JRSoftware.InnoSetup` でインストールできます。
- インストーラーで WebView2 ランタイムも導入できるようにするには、Microsoft の Evergreen Bootstrapper（`MicrosoftEdgeWebview2Setup.exe`）を `installer\redist\` に置きます。
- バージョンを変えるときは、`src\AIMultiBrowser\AIMultiBrowser.csproj` の `<Version>` と `installer\AIMultiBrowser.iss` の `AppVersion` をそろえて変更します。

### ソースコードの構成

```text
src/AIMultiBrowser/
├── App.xaml(.cs)              起動・単一インスタンス・ウィンドウ管理・アカウント管理・状態保存
├── Models/
│   ├── AppSettings.cs         settings.json の型
│   └── AiService.cs           対応サービス（ChatGPT・Claude・Gemini）の開始ページと色
├── Services/
│   ├── BrowserEnvironment.cs  共有 WebView2 環境（ユーザーデータフォルダー1つ＋アカウントごとのプロファイル）
│   ├── WebViewConfigurator.cs ページ移動の制限・新規ウィンドウ・外部プロトコル・権限・右クリックメニュー
│   ├── Allowlist.cs           allowlist.json（アプリ内で開くドメインの許可リスト）
│   ├── SettingsStore.cs       settings.json の保存（一時ファイル→置換、.bak 保持、破損時の復元）
│   ├── DataCleaner.cs         すべてのデータを削除（終了後に --wipe-data で起動し直したプロセスが削除）
│   ├── Logger.cs              ログ（14日保持。URL のパスや会話内容は記録しない）
│   └── ExternalLauncher.cs / KnownFolders.cs / AppPaths.cs
├── Views/
│   ├── MainWindow             タブバー兼タイトルバー（ドラッグ並び替え・右クリックメニュー・＋・歯車・最小化／最大化／閉じる）
│   ├── BrowserTab.cs          1タブ＝1アカウント。遅延読み込み・非表示時のメモリ目標「低」・エラー表示
│   ├── PopupWindow.cs         ログイン用ポップアップ（同じプロファイルを使用）
│   ├── SettingsWindow         設定画面（このアプリについて・ライセンス情報を含む）
│   └── Dialogs.cs             名前入力・アカウント追加・ライセンス情報の表示
└── allowlist.default.json     許可リストの既定値。初回起動時に config/allowlist.json へ保存される
installer/AIMultiBrowser.iss  Inno Setup 6 用のインストーラー定義
tools/publish.ps1              配布用ファイルの作成（自己完結型・ReadyToRun の単一 EXE＋インストーラー）
tools/make-icon.ps1            アプリアイコンの生成
LICENSE                        MIT License（EXE にも埋め込み、設定画面で表示）
THIRD-PARTY-NOTICES.md         同梱するサードパーティ製ソフトウェアのライセンス表示（同上）
```

## ライセンス

[MIT License](LICENSE) で公開しています。

Copyright (c) 2026 @nstation

配布ファイルに含まれるサードパーティ製ソフトウェア（Microsoft Edge WebView2 SDK・.NET ランタイム）のライセンスは、[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) を参照してください。アプリの設定画面の「ライセンス情報...」からも確認できます。
