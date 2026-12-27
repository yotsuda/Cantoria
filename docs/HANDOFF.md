# Cantoria 引き継ぎ (HANDOFF)

楽譜 (音符と音節、秒で) を受け取り、歌声を返すライブラリ・CLI・VS Code 拡張。エンジンは
DiffSinger (プロセス内の ONNX)、Sinsy・UTAU (プロセス内)、VOICEVOX。NEUTRINO は 2026-12-16 に外した。主な呼び手は Lily#。
リポジトリは `C:\MyProj\Cantoria` (GitHub: yotsuda/Cantoria)。下のパスはリポジトリの根から。
2026-11-21 に作った (それまで引き継ぎのファイルはなかった)。

## 現在地 (2026-12-27)

- **0.8.0 の用意をした** (2026-12-27、オーナーの指示「進めて」。Lily# 0.21.0 の前に出す)。版は 5 か所 (`package.json`・`package-lock.json` の 2 つ・
  Cli と Core の csproj)、CHANGELOG の Unreleased を `## 0.8.0` に。**YamlDotNet を 15.1.2 → 18.1.2** (NU1903、GHSA-r5w3-c3gf-w53h が
  2026-12-02 に出て、警告がエラーなので build が止まっていた。API はそのまま通った)。dotnet test 404・npm test 65 が通り、`cantoria voices` が
  Qixuan と NIT SONG070 F001 を挙げ、`examples/yukiyakonko.json` を Qixuan が歌った。`72058f8` の push 後の CI・macOS singing は緑。
  release.yml の空打ち (run 52058419285) は Pack で赤: 18.1.2 のパッケージに LICENSE.txt が無い (ライセンスは式 MIT だけ) → 本文を
  `tools/licenses/YamlDotNet-LICENSE.txt` に置いて写す (「Pack: YamlDotNet's license text…」の commit。win-x64 の VSIX をローカルで作り、licenses に入るのを見た)。
  **次**: オーナーが push → 空打ちをもう一度 (入力なし) → 緑なら
  タグ `v0.8.0` → Marketplace に 4 ターゲット。そのあと Lily# が `CANTORIA_MIN_VERSION` を 0.8.0 に上げて 0.21.0 を出す。

- **NEUTRINO をエンジンから外した** (2026-12-16、オーナーの決定)。経緯: Cantoria が呼ぶ Tau v3.2.x は 2026-11 で配布終了、規約は 2026-12-11 に改定
  (第4条(3)・第6条2項: 外部製品で歌声生成を提供するなら事前の個別許諾)。Cantoria は許諾を持たないので外した。設計の記録は design.md §3.1。
  - **オーナーの問い合わせとその答えはリポジトリの外** (`C:\Users\ytsud\Downloads\Cantoria-NEUTRINO-inquiry-2026-12-16.md`)。私信なので、
    公開する文書・コミットには書かない (オーナーと決めた 2026-12-16)。外した理由は、公開されている規約の改定で書く。
  - **実装は `v0.7.1` と、ローカルのタグ `neutrino-last`** (外す直前のコミット。push しない、オーナーと決めた)。戻すなら先方の許諾が先で、そのときは新しい版の
    呼び口に合わせて作り直すことになるはず (オーナーと決めた: コメントアウトでもビルドから外したファイルでもなく、履歴とタグで残す)。
  - dotnet test 404 件 (NEUTRINO の試験を消して 441 から)、npm test 65 件が通る。
  - 契約の変わったところ (CHANGELOG の Unreleased に **Breaking** 2 つ): `neutrino/` の声、`--neutrino-dir`・`CANTORIA_NEUTRINO_DIR`・
    cantoria.json の `neutrino.folder`・`--threads`・`--keep`・`--backend`、拡張の `cantoria.neutrino.*` と Choose NEUTRINO Folder、`status().neutrinoFolder`、
    種類 `phrase-failed` がなくなった。素の名前 (`MERROW`) はどの声も指さない。**声を渡さない `sing`・`serve` は `plan` の既定の声で歌う**
    (`Engines.DefaultVoice`: 設定の既定の女声、なければ言語を歌う最初の女声。前は MERROW)。Sinsy と UTAU が使うかなの確かめは `Kana.NotKanaProblem` に移した。
  - 版を上げて出すのはオーナーの指示で (Breaking なので 0.8.0 が自然)。
  - **Lily# に頼んだ** (2026-12-16、Lily# のセッションへ直接): NEUTRINO の案内・例 (`neutrino/MERROW`)・Choose NEUTRINO Folder のボタン・`phrase-failed` を外す。
    site の歌 (`Zunda-to-Metan-no-Jikoshokai.lys` など) の NEUTRINO の声も。Lily# が同じ日に入れた (`c5312cbc2`、未 push)。見て **done**。
    例の声は diffsinger/Qixuan・diffsinger/TIGER・sinsy/nitech_jp_song070_f001 に、site の Zunda-to-Metan は voicevox/ずんだもん-ノーマル と
    voicevox/四国めたん-ノーマル に (スタイル名は VOICEVOX を起こして確かめた)。songs-body.html の公開済み動画のクレジット (NEUTRINO) は残した。
    **Cantoria 0.8.0 は Lily# のこの版と合わせて出す** (Lily# の古い版は、なくなった `cantoria.chooseNeutrinoFolder` を呼ぶボタンを出す)。
    順は Cantoria 0.8.0 が先 (2026-12-27): Lily# 0.21.0 は最低版を 0.8.0 に上げ、NEUTRINO で歌う 0.7.1 の上では動かない。

- **0.7.1 を出した** (2026-12-14)。タグ `v0.7.1` = `7d160a7`、Release (run 49125563642) は緑で、4 ターゲットとも「is listed」。
  GitHub Release に VSIX 4 つ。12-12 に強化したワークフローで初めての公開も通った。Lily# 0.20.0 より先に出した (Cantoria は Lily# の版に頼らない)。
  Lily# は最低版を 0.7.1 に上げてから、UTAU のフォルダのボタン (依頼 6) を足す。
- **0.7.1 を用意した** (2026-12-13、オーナーの指示。Lily#・Shosa・Bamen・Suonatore とそろえて出す)。中身は Choose UTAU Voicebanks Folder… だけ (Breaking なし、patch)。
  版を上げ CHANGELOG を `## 0.7.1` に。dotnet test 441 件・npm test 67 件が通り、手元で win-x64 の VSIX ができた。
  - オーナーが 2026-12-12 にワークフローを強化した 3 コミット (`370ead2` vsce 4.1.1 固定、`19e0a89` 権限は読みだけ・アクションをコミットに固定、
    `fda5d87` Node 24 のアクション) が push 前で、release.yml が変わった。**タグの前に**: push 後の CI (4 OS と macOS singing) が緑か、
    release.yml を手で (入力なし = 試験と pack だけ) 動かして 4 つの VSIX ができるかを見る。
  - **見た (2026-12-13)**: push 後の CI と macOS singing は `e62e4b1` で緑 (run 49122245213・49122245298)。release.yml の空打ち (run 49122641130) も緑で、
    新しい固定アクションで最後まで通った。4 つの VSIX は v0.7.1、win32-x64 は PE x64、win32-arm64 は PE ARM64、linux-x64 は ELF x86-64、
    darwin-arm64 は Mach-O ARM64 (cantoria・sinsy・world とも)、どれも sinsy-dic つき。固定アクションの SHA は 6 つがタグと一致。
    action-gh-release は `v3.0.5` に固定 (`v3` は 2026-12-13 に v3.0.6 へ動いた。注の `# v3` は `# v3.0.5` が正確)。
  - 2026-12-14: Cantoria を Lily# 0.20.0 より先に出してよい (Cantoria は Lily# の版に頼らない)。CHANGELOG の「Lily# offers it…」は
    Lily# がまだボタンを足していないので消した (Lily# は最低版を 0.7.1 に上げてから足す)。**タグはこの直しのコミットに打つ** (push 後の CI を見てから)。

- **0.7.0 を出した** (2026-12-03、オーナーの指示)。版を上げ (package.json・package-lock.json 2 か所・Cli と Core の csproj)、CHANGELOG の
  Unreleased を `## 0.7.0` に (`529fc6b`)。push 後の CI は緑 (run 47053150310)。タグの Release (run 47053666601) は**赤**: darwin-arm64 が
  「accepted but is not listed after 30 minutes」。ところが後で Marketplace の API (`extensionquery`、`yotsuda.cantoria`) を引くと 0.7.0 は
  4 ターゲットとも並んでいた。GitHub Release `v0.7.0` も VSIX 4 つつき。だから出し直しは要らない (同じ版は二度と受け付けられない)。
  `cantoria` → `Cantoria` の改名はオーナーが見て問題なし。
  - Lily# は Cantoria 0.7.0 の後に出す: v0.18.0 の後の Lily# は `said`・`problem`・`sing --json`・`expressions`・`voices --json` を使う。
    Cantoria 0.7.0 に Breaking はないので、Lily# 0.18.0 のままでも歌える。
  - issue #2〜#6 は 0.7.0 に入ったとコメントして閉じ、Discussion #1 に報告した (2026-12-03、オーナーが文案を承認)。開いた issue はない。
  - Lily# へ依頼 5 を出した (2026-12-03、オーナーの指示): 声がないときの案内から `cantoria.downloadVoice` を `{ language }` つきで呼ぶ
    (`docs/repro/lilysharp-requests-2026-12-03-download-a-voice.md`)。Lily# が同じ日に入れ (`42df4bda2`)、コードで見て **done**。
    案内の文に Sinsy・UTAU を足すことと walkthrough は Lily# が見送った。画面での確かめは Lily# の拡張の release 後。
  - **Lily# から依頼 6** (2026-12-03、REQUESTS.md の 6): `cantoria.chooseUtauFolder` (Choose UTAU Voicebanks Folder…) を入れた (`9d85043`、Unreleased)。
    判定は core.ts `utauFolderProblems` (音源そのものを選んだら親を名指しで断る)。この機械の `C:\Tools\utau` は通り、`C:\Tools\utau\重音テト` は断る。
    `C:\Tools` も通る (`utau` の一つ下に oto.ini があるので program の規則では `utau` が一つの音源に見える。program と同じ規則なので直さない)。
    **画面ではまだ見ていない** (F5 で)。0.7.0 を出した直後なので、Lily# 側はボタンを足すのを Cantoria の次の版まで待つ (オーナーの決定 2026-12-03)。
    次の版を出したら Lily# に知らせる (REQUESTS.md の 6 を見て最低版を上げ、ボタンを足す)。

- **拡張は設定を `cantoria.json` にも書く** (2026-12-02、Lily# の求め。Unreleased、push 前)。コミットは `dd7e30b` `e038bf0`。
  - 理由: Lily# の AI の道具 (`lysc mcp` と Copilot の `listVoices`) が `cantoria voices --json` で声を聞くようになった。program は
    フォルダを環境変数か `cantoria.json` からしか読まず、拡張の設定は VS Code の中だけだった (program だけでは Sinsy 1 声しか見えなかった)。
  - 拡張 (`programSettingsText`・`writeProgramSettings`): 起動時と設定の変更時に、設定してある項目だけを書く。ファイルの他の項目は残し、
    JSON でないファイルには書かない。
  - 場所は **Windows で `%APPDATA%\Cantoria`** (オーナー決定: `%APPDATA%` はほとんどが製品名の大文字始まり)、他の OS は
    `~/.config/cantoria` のまま。CLI は `Engines.SettingsFolder`。前の `cantoria` フォルダは拡張が大文字小文字だけ直す (`otherCaseOf`)。
    Windows は大小を区別しないので外の呼び手 (Sonada) にも影響なし。
  - 確かめた: program が 19 声を読む (オーナーの機械)。**残り**: 拡張を入れ直して `cantoria` → `Cantoria` の改名をオーナーが見る。
  - 既知: 拡張が自分のポート (50121) で起こした VOICEVOX は program からは見えない。
  - `npm test` は先に `tsc --noEmit` (`2bf5ee8`。テストのビルドは core しか型チェックしなかった)。

- **表情・vibrato・bend を NEUTRINO・VOICEVOX・Sinsy にも広げた** (2026-12-01、オーナーの求め。Unreleased)。共通の部品は `PitchEdit.cs`
  (vibrato と bend と kobushi を f0 に、whisper と breathOut の尾を無声に、音量を下げる)。
  - VOICEVOX: query の f0・volume を書き換え、crisp は音素の frame_length を `note_id` で延ばす。
  - NEUTRINO: timing だけ → .timing.lab で crisp → f0 だけ → .f0 (float32 Hz、10 ms) を書き換え → 音、の 3 段。
  - Sinsy: shim に `cantoria_sinsy_synthesize_edited` (lf0 を合成の前に。MSD の行を後ろへ回す)。**native を変えた**。`046f5da` は CI の 4 OS で
    ビルドされ緑 (run 46590595577)。その後の Sinsy の直し `55e04b9` も shim を変えた (push 前、push 後の CI を見る)。
  - **測って分かった**: f0 = 0 で息になるのは Sinsy だけ。VOICEVOX は 1.5 kHz のブーン、NEUTRINO は音符のまま鳴る
    (11-29 の「VOICEVOX は f0=0 で囁き」は測り違いだった。expressions §2 に訂正)。だから whisper は Sinsy だけ、NEUTRINO・VOICEVOX の
    breathOut は音量が消えていくだけ。
  - 試験 `ExpressionsHeard` (4 音の楽譜、音高の幅と有声の割合と音量)。Sinsy は CI で走る。NEUTRINO は `CANTORIA_NEUTRINO_DIR`、
    VOICEVOX は `CANTORIA_VOICEVOX_URL` (この機械では engine を `--port 50121` で起こした) があるときだけ。
  - **Sinsy の直し** (2026-12-01、オーナーの耳「か が か に聴こえない」「な の直前にノイズ」): な・ま の頭の吹き上がりを
    `SinsySinger.Deburst` で抑え、whisper は母音だけを 0.35 倍に (shim が母音を息にしたフレームに印を返す)。**オーナーの耳: 改善した**。
    短い休みの後の子音が拍の 0.2 s 後に弱く出る件は、**オーナーの耳で「タイミングはこれで良い」** (2026-12-01)。直さない。
    同じ日の聞き比べで、休みなしの「な」の前にノイズ → Deburst が吹き上がりを前後の大きいほう (直前の母音) までしか下げて
    いなかった。前後の小さいほうの 1 割へ (design.md §3.4)。**オーナーの耳: 直っている** (2026-12-02)。
  - **NEUTRINO・VOICEVOX の音もオーナーの耳で良い** (2026-12-01)。聞き比べは `CANTORIA_KEEP_SUNG` に folder を渡して `TheExpressionsOfThePitch_AreHeard` を走らせると
    `expressions-{sinsy,neutrino,voicevox}.wav` ができる (今は scratchpad の `keep`、消えうる)。

- **Sonada の issue #2〜#6 を全部入れた** (2026-12-01、オーナーの選択「勧めで」。0.7.0 で出し、2026-12-03 に閉じて Discussion #1 に報告した)。コミットは `c7b381a` `ac523e6` `9cdd12f` `6229f86` `c92c893` `c3a589a` `badf734`。
  - #2 `offers` / `fetch` の `--offers <file>` (README「Offers of your own」)。https と size・SHA-256 で固定、Cantoria 自身の id は断る、utau も (`fetch --utau-dir`)。
  - #3 声の folder の `cantoria.yaml` (`gender`、`languages`)。`VoiceFile.cs` と拡張の `voiceFileOf`。性別はファイル > 表、言語は「ファイルの並び ∩ 読める言語」。
  - #4 筆音クミ 3 言語を UTAU で: `UtauKoreanPhonemizer` (CVC KOR、Carry を使う)、`UtauVccvPhonemizer` (VCCV 英語、`UtauEnglishPhonemizer.Phrases` を共有)、
    `UtauChinesePhonemizer` (JOAN & OSCAR、`ChinesePhonemizer.Pinyin`)。音源は `C:\Tools\utau\Kumi - Korean` / `Kumi - English` / `Kumi - Chinese`
    (zip は `_dl`)。OneDrive は shares API が 401 で、Web の匿名 token で取れた (design.md §3.5「Fetching Kumi」)。
    どれも全音 0.1 半音以内。**オーナーの耳 (2026-12-01): 3 つとも「ちゃんと歌えているように聴こえる」**。ただし韓国語・中国語は
    オーナーが話せないので発音の正しさは確かめられていない (確かめるなら韓国語の友人・中国語の答え手に、`docs/listening-2026-11-21.md` の形で)。聞き比べ `scratchpad\kumi\kumi-ko.wav`・`kumi-en.wav`・`kumi-zh.wav` (消えうる。
    楽譜は同じ folder の `arirang.json`・`twinkle.json`・`zh.json`、`--voice "utau/Kumi - Korean" --utau-dir C:\Tools\utau`)。
    ついでに直した: 一つの folder の中では自分の oto.ini を下の folder より先に読む (クミ中国語の `Presamp oto` が隠していた)。
  - #5 win-arm64: CI と release に `windows-11-arm`、pack は 4 つ (`win32-arm64`、DirectML の ARM64)。**CI は 4 OS とも緑** (2026-12-01、run 46545541634):
    ARM64 のランナーでネイティブをビルドし、試験 434 件が通り、publish した本体が ONNX Runtime 1.23 を読み、Sinsy で歌った。DirectML は
    「display adapter handle is invalid」で CPU に回った (ランナーに GPU がない。実機の GPU では未確認)。
    `build-native.ps1` は ARM64 の機械では vcvarsarm64。この機械には ARM64 の C++ ツールがない (手元で win-arm64 のネイティブは作れない)。
    **大事な発見**: publish の RID は参照される Core のビルドに届かない。Windows から linux-x64 を publish すると win-x64 の `cantoria_sinsy.dll` が入っていた
    (sinsy 以後まだ release していないので実害なし。release.yml の pack は `.so` が無いと断るので止まるはずだった)。Cli が Core に `CantoriaRid` を渡し、
    Core は RID ごとの folder にビルドする。pack は Windows の DLL の machine (x64 / ARM64) を確かめる。
  - #6 README「Compatibility」: 1.0 前は minor で壊しうる (CHANGELOG に **Breaking**)、1.0 から SemVer。終了コードも書いた。

- **初めての外部の呼び手** (2026-11-30): The Dabom Project (dabom.org、視覚障害者向けのソフト) の音楽エディタ Sonada が
  cantoria.exe 0.6.0 を同梱して呼ぶ (`sing … --voice diffsinger/<name> --voices-dir … --cpu`)。声は Chiaki
  (chiaki.ch、作者の許可を得て公式から取らせる)。メールで 8 つの質問 (同梱とクレジット、CLI と JSON の安定性、声、
  アプリ独自の申し出、声のメタデータ、再配布できる声、DirectML と ARM64、バグ報告先)。返信はオーナーが送る。GitHub への投稿も頼む。
  - Chiaki を `VoiceGenders` に female で載せた (オーナーの決定、次の版)。`C:\Tools\voices\Chiaki` (v1.6、Hugging Face
    chiakic/chiaki-diffsinger) が手を入れずに ja・ko・zh・en を歌った (CPU、7 s の句が 6〜10 s)。vocoder は声の中の `dsvocoder`。
  - Discussion #1 に 8 つの質問と答えが載った (2026-11-30)。そこから分けた #2〜#6 は 2026-12-01 に全部入れた (上)。

- **roadmap E: utau を入れた** (2026-11-28、オーナーの求め「utau エンジンのサポートを追加して」。Unreleased)。設計は `docs/design.md` §3.5。
  - WORLD (mmorise、Modified BSD) を `native/world` の `cantoria_world` に。`native/` は sinsy と一つの CMake になり、
    **`tools/build-sinsy.ps1` は `tools/build-native.ps1` に名前を変えた** (CI・release・pack-extension も)。
  - Core `Utau/`: `UtauVoicebank` (oto.ini・prefix.map・character.txt、UTF-8 でなければ Shift_JIS)、`UtauPhonemizer`
    (かな→ `a か` / `- か` / `か`)、`UtauSinger` (WORLD で解析・伸ばし・楽譜の音高で合成、preutter・overlap で重ねる)。
    CLI `--utau-dir` (`CANTORIA_UTAU_DIR`、`utau.voices`、既定 `~/Cantoria/UTAU`)、拡張 `cantoria.utau.voicesFolder`。
  - 試験 `UtauTests` は自前の合成音源で歌うので CI の 3 OS で歌う (音源を取りに行かない)。実音源は `CANTORIA_UTAU_VOICE`。
  - この機械の音源: `C:\Tools\utau\重音テト` (公式の TETO-tandoku-100619.zip、単独音)。zip の名前は Shift_JIS で、
    Windows の展開では化ける (`ZipFile.ExtractToDirectory(…, Encoding.GetEncoding(932))` で展開した)。
    **Download a Voice で UTAU 音源を配るときは、zip の名前の文字コードに注意。**
  - この機械の音源は ほかに `重音テト統合` (TETO-tougou、単独音 + 連続音)、`namineritsu_mabayu` と `namineritsu_uruha`
    (波音リツ CVVC、r73_mabayu_uruha.zip の中の zip。A3・Eb4・A4 の三音階を prefix.map で)。
  - 連続音で D4C の LoveTrain が「い」の後半を雑音と判定し息で歌われた → D4C の threshold を 0 に (Harvest が有声を決める)。
    CVVC は `a k` の橋を前の音の終わりに、句の終わりは `a -` / `a R` で。
  - オーナーの評 (2026-11-28): 「DiffSinger や Neutrino と比べるとかなり不自然な声だが、GPU なしで動かせるので入れる価値がある」。
    聞き比べ用 `utau-teto-cv.wav`・`utau-teto-vcv.wav`・`utau-ritsu-cvvc.wav` (scratchpad、消えうる。
    作り直しは `cantoria sing examples/yukiyakonko.json --voice utau/重音テト統合 --utau-dir C:\Tools\utau -o x.wav` など)。
  - **英語を入れた** (オーナーの選択「次は 1 英語の音源 が良い」): `UtauEnglishPhonemizer` が X-SAMPA の英語 CVVC
    (重音テト English の並び: `- tw` `wI` `I N` `st` `tA` `A r-` `l mz-`) を歌う。語の読みは DiffSinger と同じ `EnglishG2p`
    (CMU 辞書、なければモデル)。音源の言語は別名から (`LanguagesOf`: かながあれば ja、`- @` などがあれば en)、拡張も同じ規則。
    音源は `C:\Tools\utau\重音テトEnglish` (公式 TETO-English-150401.zip の `重音テト音声ライブラリー` を平らに置いた)。
    Twinkle を 8.3 s → 2.3 s、全音 0.1 半音以内。試験は `CANTORIA_UTAU_ENGLISH_VOICE`。
    オーナーの耳で 5 回直した (「we-ketz」→ 子音の連なりの長さ、語頭の t は楽譜が 0 s 始まりで切れていた、
    「kEtz」→ l の前の弱い母音を U に、l は短く)。評 (2026-11-28): 「今までの中で一番自然。人工音声っぽさは残るが、いったんはこれで良い」。
    経緯は design.md §3.5。button などの n・m の前の弱い母音 (短くして子音を保つ) はまだ聞いてもらっていない。
    `utau-teto-en.wav` (作り直し: 試験の `Twinkle()` と同じ楽譜を JSON にして `--voice utau/重音テトEnglish`)。
    筆音クミ en は VCCV (`-ka` `ak` 型) で別の割り当てが要る (1.1 GB、OneDrive)。ARPAsing も未対応。
  - まだ: 英語の VCCV・ARPAsing、音源自身の音高の揺れ (modulation)、flags、解析の disk cache、音源の配布 (候補は
    `docs/utau-voices-2026-11-28.md`: 日本語は波音リツ・足立レイ、英中韓は筆音クミ。重音テトは TWINDRILL に聞くのが先)。
    `findEngines` は OpenUtau の Singers に UTAU 音源 (oto.ini) があれば `utau.voicesFolder` にも勧める (2026-11-28。DiffSinger の声と同じ folder でよい。
    今の UTAU の folder に音源があれば選択肢の印を外して出す)。**画面ではまだ見ていない**。この機械の Singers (OneDrive の Documents) には oto.ini のない 藍音クラ だけで、勧めるものはない。
  - **CI (2026-11-28 run 46128986717)**: Windows・macOS は緑 (WORLD のビルドと `UtauTests` も)。Linux は
    `cantoria_world.cpp` の `size_t` が gcc で未定義で赤 → `<cstddef>` と `std::size_t` で直した (`459cd25`)。
    次の run 46129385955 で 3 OS とも緑、Linux も 383 件通り skip 0 (`UtauTests` も歌った)。

- **roadmap E: sinsy を入れた** (2026-11-28、オーナーの選択「E をやって」。Unreleased)。設計は `docs/design.md` §3.4。
  - `native/sinsy/` (CMakeLists と `cantoria_sinsy.cpp`) を `tools/build-native.ps1` が `native/out/<rid>/` へ作り、
    Core の csproj が DLL と `sinsy-dic/` をプログラムの隣へ写す。`native/out` は git に入らない (`out/`)。
    **ビルドしていない機械では sinsy は「この build にはない」と言うだけ**で、ほかは動く。
  - shim は Sinsy にラベルだけ作らせ、hts_engine を自分で回す。理由は音域: f001 は G#3 より下を全部 G#3 で歌った。
    `SinsySinger.Shift` で句を C4〜E5 に移して歌わせ、half tone で戻す。
  - 声は `C:\Tools\sinsy` に置いた (テストは `CANTORIA_SINSY_VOICE` に .htsvoice)。`cantoria fetch nitech-song070` で入る。
  - 拡張: `cantoria.sinsy.voicesFolder` (空なら `~/Cantoria/Sinsy`)、声の一覧、Download a Voice に 2 つ目の申し出。
  - CI は 3 OS とも緑 (2026-11-28、run 46094161029 以降。Linux・macOS での sinsy のビルドも)。WSL はこの機械にない (ディストリビューションなし)。
  - **オーナーの耳** (2026-11-28): 「いちおう日本語で歌っているように聴こえる」。聞き比べ用 `sinsy-yukiyakonko.wav` (2026-11-28 に作り直した。scratchpad、消えうる。作り直しは
    `cantoria sing examples/yukiyakonko.json --voice sinsy/nitech_jp_song070_f001 --sinsy-dir C:\Tools\sinsy -o x.wav`)。
  - この例では stderr に hts_engine の `HTS_set_specified_duration: Specified frame length is too short.` が 1 行出る
    (11 番目の音符「こん」を足すと出る。1 句目の同じ「やこん」では出ない)。HMM が出した長さがその音素の状態の数
    (5 フレーム = 25 ms) より短く、hts_engine が各状態を 1 フレームに切り上げただけで、歌は続く。ずれは数 ms。
    hts_engine の HTS_error が stderr へ直に書くので、黙らせるには第三者のソースに手を入れることになる。今は放っておく。
  - **⚠️ build-native.ps1 を共有のコンソールで動かすとき**: vcvars64 の環境は終わりに戻すようにした。戻す前の版で
    `Platform=x64` が残り、以後の `dotnet build` が `bin\x64\` に出て古い DLL を走らせた (2026-11-28)。

- **GPU のない機械で Download a Voice が sinsy を勧める** (2026-11-28、オーナーの求め。Unreleased)。
  - Core `Gpus.Hardware()` が DXGI でハードウェアのアダプターを数える (software の flag と Microsoft の vendor 0x1414 を除く。
    Basic Render Driver、ドライバーのない GPU の Basic Display Adapter、Remote Display Adapter)。Windows 以外は空。
  - `OnnxProvider.Auto` はハードウェアの GPU がなければ DirectML を試さず CPU (`NoGpuNote`)。software adapter の DirectML は CPU より遅いはず
    (**GPU のない機械では測っていない**。この機械は RTX 5070 Ti と Intel Graphics)。
  - `cantoria providers --json` = `{gpus, auto, note}`。拡張の `offerRows` (core.ts) が auto が CPU なら CPU で速いエンジン (sinsy) を
    ★ で先頭に、各行に速さを一言。`cantoria.downloadVoice` は `{ language }` を受け、その言語を歌う声だけを勧める。
    **Lily# からはまだ渡していない** (声がないと Lily# が知ったときに language 付きで呼ぶのが自然。Lily# 側の仕事)。
  - **画面ではまだ見ていない** (F5 の確かめと一緒に)。
- **0.6.0 を出した** (2026-11-27。GitHub Release、Marketplace に 3 ターゲットとも listed。HEAD `d7a0fe3` = v0.6.0、
  その後のコミットはない)。以下はその用意の記録。
- **0.6.0 を用意した** (2026-11-26、オーナーの選択で Unreleased を全部入れる)。きっかけは Lily# Studio への
  `extensionDependencies` (Cantoria を入れると Lily# も入る)。試験 355 件と `npm test` が通り、VSIX 3 つが作れた。
  Download a Voice は VS Code の中でオーナーが試し、通った (2026-11-26)。push・タグはオーナー。
  同じ日に足したもの: Qixuan を女声の表へ、**Add a Voice of Your Own…** (自分で選んだ DiffSinger の声の置き場所を図で見せる)、
  一段深く展開された声 (Windows の「すべて展開」で `voices\X_v1\X\dsconfig.yaml`) を見つけて **Move It Up** で一段上げる
  (`core.ts` の `voicesTooDeep` / `moveVoiceUp`。二段下を黙って読まないのは、`diffsinger/A/B` が「声 A の話者 B」だから)。
  この三つは **画面ではまだ見ていない**。
- **0.5.0 を出した** (2026-11-20〜21)。GitHub Release に VSIX 3 つ、Marketplace に 3 つのターゲットとも
  listed。中身は `editors/vscode/CHANGELOG.md` の 0.5.0 節。
- **リリースの直前に直したこと**: CI が ubuntu と macOS で赤だった。`NoSoundForTests` が Windows の
  パス (`\`) を渡し、`Path.GetFileName` が Windows でしか `\` で切らないため (試験だけの誤り)。
- **0.5.0 の後 (Unreleased、`942ecba`)**: roadmap C の二つの穴を埋めた。
  - 中国語: 漢字を語で読む (长城 chang、长大 zhang、银行 hang)。`ChinesePhonemizer.Read` が音符をまたいで
    漢字の並びを最長一致で語に切る。表は `src/Cantoria.Core/DiffSinger/pinyin-phrases.txt`
    (phrase-pinyin-data の pinyin.txt から `tools/Generate-PinyinPhrases.ps1` で生成。自前の訂正の表もこのスクリプトの中)。
  - 韓国語: 終声を次の母音へ (밥이 바비、같이 가치、좋아 조아)。`KoreanPhonemizer.Carry`。
    音符をまたいでも運ぶ: hyphen があるとき、または**休符も息継ぎもなく続くとき** (`KoreanPhonemizer.SungOn`)。
    Lily# は韓国語の音節を空白で区切り hyphen を付けない (walkthrough のアリラン、site の Spring-Breeze-Bicycle) ので、
    hyphen だけでは一度も効かなかった (2026-11-21 に確かめ、ユーザーの決定で Cantoria 側で運ぶことにした)。
    運ぶ二つの音符の間では `PhrasedSinger` がフレーズを切らない (`CarriesAcross`)。
    語の境は楽譜に書かれていないので、次の音節で決める: 助詞・語尾の頭 (`KoreanPhonemizer.Endings`: 이 을 은 에 아 어 …)
    ならそのまま運ぶ。それ以外の音節は語の頭とみなし、代表音にして運ぶ (꽃 위 꼬뒤、옷 안 오단)。ㅣ・y 母音の前では運ばない
    (꽃잎이 は 꽃이피。꼰닙 の ㄴ添加は複合語ごとに違い、금요일 그묘일 には起きない)。
    語尾と同じ形で始まる語 (이름、아래) は語尾と読まれる (꽃 아래 が 꼬차래)。
  - diffsinger/Nishiren で韓国語・中国語とも描けることは確かめた (hyphen なしの 밥|이 が 바|비 と読まれることも)。
    **耳ではまだ聞いていない。** (描くたびに音が少し変わる (サンプリングが乱数) ので、wav の hash では比べられない。)
    読みだけを見るなら、Cantoria.Core を参照する小さな console で `KoreanPhonemizer.Carry` / `ChinesePhonemizer.Read` を呼ぶのが早い。

- **音符ごとの `phonemes` 上書き** (roadmap C) を入れた (2026-11-21)。`SungNote.Phonemes` (声の記号を空白区切り、
  `ko/` などの前置きは省ける)。DiffSinger だけが歌う (`DiffSingerSinger.Render` の語を作る輪で辞書と運びを飛ばす)。
  NEUTRINO・VOICEVOX は歌詞を読む。知らない記号は `NotAPhoneme` が duration を含む全モデルで調べ、
  `has no sound for "…" (note N` の言い回しで返す (今は種類 `no-sound` と `notes` で返り、Lily# はそれで音符を指す)。diffsinger/Nishiren で
  발|병 (`pp y eo NG`) を描けることと、`yeo` が断られることを確かめた。**Lily# 側で書く手段はまだない**
  (Lily# のリポジトリの仕事。音節に読みを付ける仕組みに倣うのが自然)。**依頼した (2026-11-22)**:
  `docs/repro/REQUESTS.md` の 1 (bend は 2)。Calamo・Orecchiante・Shosa と同じ 1 枚の形。セッションの頭で状態を見て、
  `fixed` なら確かめて `done` にする。**1・2 とも done (2026-11-26)**: Lily# は `병[/pp.y.eo.NG/]` と、
  `@scoop` `@plop` `@fall` `@doit` `@glissando` `@slide` から bend を作って送る (Lily# の拡張は未 release)。
- **音符ごとのピッチベンド `bend`** (roadmap D、試行) を入れた (2026-11-21)。`SungNote.Bend` = (音符の頭からの秒, セント)
  の点の並び。点の間は cos でなめらか、最初の前と最後の後は保つ、音符の外は 0。`Bend.cs`、ビブラートの後・variance の前に
  f0 へ足す。phrase の鍵に `|bend1 …`。TIGER で「音符全体 −300」が 3 半音下で歌われる試験 (`DiffSingerSingerTests.ABendWrittenOnANote_IsSung`、
  声があるときだけ走る) が通った。**耳ではまだ聞いていない** (ビブラートの試行はオーナーの耳で形を直した。ベンドも聞いてもらう)。
  Lily# からはまだ送らない (`\bendAfter`・グリッサンドから作るのは Lily# の仕事)。D の残りの legato (スラー) は
  調べて見送った (理由は roadmap D: 声に glide の入力がなく、歌のスラーはほぼ melisma で Lily# が melisma として送る)。

- **roadmap F (どの機械でも歌える) を始めた** (2026-11-21、オーナーの選択)。声の規約の調査は `docs/voices-2026-11-21.md`。
  配れて歌で稼ぐのも許し、Cantoria のような推論プログラムも明記して許すのは DiffSinger の **Qixuan 绮萱** + OpenVPI の
  **pc_nsf_hifigan 2025.02** だけ。`C:\Tools\voices\Qixuan` と `C:\Tools\voices\pc_nsf_hifigan` に入れた。Cantoria は手を入れずに
  読み、ja・en・zh で歌い、`DiffSingerSingerTests` 7 件が通る。性別は作者が書いていないが、女声として表に入れた (オーナーの決定 2026-11-26。`VoiceGenders.cs` と `diffSingerGenders.ts`)。
  - 見つかった穴と直したこと: vocoder を持たない声は、声が名指す vocoder に関係なく設定の 1 つで歌われていた。
    `DiffSingerOptions.Vocoder()` が名指しの vocoder を探す (設定の folder・その中・その隣・声の隣)。声と vocoder を
    voices folder に並べれば設定なしで歌う。
  - 聞き比べ用の wav (scratchpad、消えうる): `qixuan-ja.wav`・`qixuan-zh.wav`・`qixuan-en.wav`。
    **オーナーの耳: どの言語もちゃんと歌えている** (2026-11-21)。
  - **F の本体を作った** (2026-11-21): `VoiceOffers` (Core。申し出・規約の要点・SHA-256 で固定した 2 つの release file。
    `.X.download` に落として `.X.unpacking` に展開し、そろってから名前を付ける＝途中で止まっても何も残らない。zip の外へ出る
    entry は断る)、CLI の `offers` / `fetch <id> [--voices-dir] [--json]`、拡張の **Download a Voice…** (`downloadVoice`:
    規約を modal で見せ「Read the Terms」で原文、同意で fetch、進み具合、止めたら残りを消す。voices folder が空なら
    `~/Cantoria/DiffSinger` にして設定する (2026-11-26 までは `~/Cantoria/voices`)。`checkSetup` と「no voice to list」の警告の先頭ボタン)。
    CLI で GitHub から空の folder へ 15 秒、vocoder 設定なしで歌えた。**VS Code の中ではまだ動かしていない**。

- **Mac で最適に歌う準備** (2026-11-28、オーナーの求め「mac はないが、可能な限り最適な実行を mac でも」。Unreleased)。
  - `OnnxProviders.CoreMLDefaults` (今は MLProgram・ALL・`Models=vocoder`、下の「決めた」) に、環境変数 `CANTORIA_COREML`
    (`key=value;…`) を上書きして CoreML に渡す。`Models=` (空) で全モデルを CoreML に。
  - `tools/bench-providers.ps1`: `cantoria serve` で同じ楽譜を 1 回目 (読み込み・コンパイル込み) と半音上げて warm で歌い、秒の表と WAV。
    この機械で Qixuan 7 秒: CPU 15.4 / 17.1 s、DirectML 8.0 / 2.4 s (1 回目 / warm)。
  - `.github/workflows/mac.yml`: macOS ランナーで `cantoria fetch qixuan` し、cpu と CoreML の 4 設定を測る。job summary に表、
    artifact `macos-singing` に WAV。ランナーは VM で Metal がないので、GPU の速さは測れない。
    **1 回目 (2026-11-28、緑)**: CPU 20.0 / 18.6 s。MLProgram は全モデルだと duration の linguistic で落ちる (attention の
    長さ 0 の slice を CoreML EP が断る)。NeuralNetwork は歌い 17.9 / 14.4 s (グラフが 45〜68 個に切れ、CoreML は半分ほど)。
    そこで `CANTORIA_COREML` に `Models=acoustic,vocoder` (CoreML に回すモデル、残りは CPU) と、serve の `CANTORIA_TRACE`
    (モデルごとの秒を stderr に) を足し、表に warm の dur・pitch+acoustic・vocoder の列。
    **2 回目**: acoustic も MLProgram では同じ理由で落ち (モデルの中の作り。Qixuan の規約で模型は変えられない)、NeuralNetwork でも
    CPU より速くない。**vocoder は CoreML NeuralNetwork で 2.35 s (CPU 7.74 s)**。VM の揺れが 3 割あるので warm を 3 回歌い最速を取る。
    **3 回目**: vocoder だけ CoreML で 0.96〜1.65 s (CPU 7.29 s)、どの設定でも歌い、WAV の音量もそろう (割れなし)。
    **決めた (2026-11-28)**: `CoreMLDefaults` = MLProgram・ALL・`Models=vocoder`、**auto は macOS で CoreML**。ALL にしたのは
    VM に GPU・Neural Engine がない (VM 最速の CPUOnly は CoreML 自身の CPU の道) から。拡張の Download a Voice は Mac で
    「on the CPU here, CoreML for its vocoder」。**4 回目 (緑)**: `auto` は runner で CoreML を選び、vocoder 1.08 s
    (CPU 5.61)、warm 17.0 s (CPU 19.7)。macOS の CI の試験も auto = CoreML で通った。
    **オーナーの耳: CPU と CoreML の vocoder に違いはない** (2026-11-28、cpu-1.wav と coreml-Models-vocoder-1.wav)。残り: 本物の Mac の GPU。

- **歌詞に書く表情 (`ゆ@breathy`) の案** (2026-11-29、オーナーの発案「歌詞の方に直接 @ で表情を」)。`docs/expressions-2026-11-29.md`:
  各エンジンが受け取れるものを確かめた表 (VOICEVOX は実測: f0=0 で囁きになる、volume が効く、歌の「ヒソヒソ」は有声のまま)、
  語彙 (声の状態 `@breathy` `@whisper` `@tense` `@relaxed` `@dark` `@bright`、`@ord`、一回きり `@breathOut` `@crisp` `@kobushi`)、
  文法 (音節の最後に付けてその音節だけ、または `verse 2@whisper { }` でブロック全体。持ち越す状態はない)、契約 (`SungNote.Expressions`)。
  **書きやすさはオーナーから任された** (「あなたも書く機会があるテキストだ。あなたにとっても書きやすく」2026-11-29)。
  **Cantoria 側を作った** (2026-11-29、`Expressions.cs`、契約 `"expressions"`、DiffSinger と UTAU が歌う、他は言って語なしで歌う。
  `serve` の `parameters` が歌える語を返す)。測った結果と量は expressions の §6。**次はオーナーの耳で量を合わせる** (聞き比べの wav
  は scratchpad の `expr`)、それから Lily# へ依頼 (REQUESTS.md の 4、§8 の LLM 向けの文を添える。3 は下の「形」で使った)。
- **歌い手の言うことを形で返す** (2026-11-30、オーナーの指示。Unreleased): REQUESTS.md の 3。Lily# の返事で形が決まり、
  Cantoria 側を入れた (`Said.cs`、`SingReport.Say`、`SingerException.Problem`、`SungScore.Problems`)。種類の表は design.md §4.1。
  句ごとに歌うエンジンの音符の位置は `SingReport.Within` と `PhrasedSinger` が楽譜全体に直す。試験 `SaidTests`。
  Lily# の拡張は移った (Lily# `11014e5ee`)。Core の `lysc wav --singer` のために `cantoria sing --json` と種類 `no-vocoder`
  を入れた (2026-12-01、依頼の §8。`Engines.ProblemOf` が声の設定の誤りに種類を付ける)。Lily# の Core も移り (Lily# `3fa1d8e33`)、
  **依頼 3 は done** (2026-12-01)。Lily# はもう sing の文を読まないので、文の言い回しは直してよい (「keep those words」の注は外した)。
  `plan` の理由にも `problem` を付けた (2026-12-01、依頼の §10。`no-voice`・`not-installed` を足した)。Lily# がそれを読めば、文はどこでも読まれない。
- **答えに `credit`** (2026-11-30、`084cc65`): `VoiceCredits` (Qixuan・Chiaki・NIT SONG070 F001・VOICEVOX 全キャラクター)。
  `serve`・拡張の `sing`・`sing` の行・`voices --json`。表にない声は返さない (規約が求めないという意味ではない)。
- **強弱で声そのものが変わる** (2026-11-30 に作った、Unreleased。`Dynamics.cs`、詳しくは expressions の §6.1)。f は張りを増し息を減らし、
  p は息を混ぜ張りを緩める。DiffSinger は `ExpressionRow` で tension・breathiness・voicing、UTAU は `Shaped` の傾きと非周期性。
  音量の掛け算 (`SungLevels`) は残す。mf (と level なし) は声そのまま。句の鍵に level (PhrasedSinger は `ISingDynamics` のときだけ)。
  Chiaki が tense + ff (張り +9) で崩れたので、張りの足し算を ±6 で止めた。試験は `DynamicsTests`・`UtauTests.TheDynamics_…`・
  `PhrasedSingerTests.APhraseWhoseLevelsChanged_…` (399 件通る)。
  **次はオーナーの耳で量を合わせる**: 聞き比べ `scratchpad\listen\index.html` (強弱 3 声 × pp・mf・ff・cresc、強弱 + 表情、前回の表情を並べた。
  消えうる、作り方は §6.1)。重音テトは表情に合わせて単独音の `utau/重音テト` で歌った (計画では 統合)。
  量が決まったら Lily# へ表情の依頼 (REQUESTS.md の 4)。
  **オーナーの耳 (2026-11-30)**: 「おおむね、これで良い。声によっては効果がなかったり、大きすぎて元の声と違う声になっている
  ようなのもあるけど、全部の声に対して細かく微調整するのはちょっと大変」。声ごとの手での調整はしない方向。
  **声ごとの反応を測ってそろえる試みは未完** (ローカルのブランチ `wip/dynamics-response`、main に入れていない。経緯と数字は
  expressions の §6.2)。方針はオーナーの決定: 既知の声は表にハードコード、未知の声は初回に測って実行 PC に保存。
  ところが「幅」「メルの差」「波形の変化の大きさ」のどれも、囁きに寄る Qixuan の pp を小さいと測った (違いは向き)。
  **オーナーの答え (2026-12-01、expressions §6.3)**: ff はどの声でも声の特徴が失われてがなる、pp は良い、ff は音量中心に。
  重音テトの pp は息の雑音が多い。→ DiffSinger の f の量を約 1/4、UTAU の p の息を 0.3 → 0.1 に直した。
  **第 3 版でオーナーの耳 OK (2026-12-01)**: 「だいたいこのくらいで良い」、声ごとの調整は入れない。強弱はこれで区切り
  (ブランチ `wip/dynamics-response` はオーナーの指示で消した、2026-12-02)。以下は第 3 版のページの場所: (`C:\Users\ytsud\AppData\Local\Temp\claude\a23c98a2af3475fc\6239b5b1-8400-49ed-8add-be9206a6f594\scratchpad\listen\index.html`、
  消えうる)。

**次の一手**:
- 12 コミットを push した後の CI は 4 OS と `macOS singing` とも緑 (2026-12-02、run 46833399901・46833399919)。release.yml を手で動かし
  (run 46987415329、2026-12-03、緑)、4 つの VSIX の中を見た: win32-x64 は PE x64、win32-arm64 は PE ARM64 (cantoria・sinsy・world・
  onnxruntime・DirectML とも)、linux-x64 は ELF x86-64、darwin-arm64 は Mach-O ARM64、どれも sinsy-dic つき (Microsoft.ML.OnnxRuntime.dll は
  AnyCPU の managed で 0x14C)。**次の版はこのまま出せる** (版を上げるのはオーナーの指示で)。残りは拡張を入れ直して
  `cantoria` → `Cantoria` の改名をオーナーが見ることだけ。
- 筆音クミの韓国語・中国語の発音は、話せる人に聞いてもらうまで確かでない (オーナーの耳では歌えている、2026-12-01)。
- **表情の依頼を出した** (2026-12-01、REQUESTS.md の 4、`docs/repro/lilysharp-requests-2026-12-01-expressions.md`)。Lily# が同じ日に入れた
  (`21891d7a2`)。確かめた (Lily# Core で楽譜を作り Nishiren・TIGER・重音テトで歌った、§10)。breathOut を息つぎの後の最後の歌い直しへ移すのも
  入り (`3c61ac177`)、確かめて **done** (2026-12-01、§12)。Lily# ではトラック全体の `lyrics@whisper words { }` も入り、歌詞トラックは名前が必須になった。
  楽譜を作るスクリプトは
  `scratchpad\expr4\sung.cs` (`dotnet run --file sung.cs -- x.lys x.json`、Lily# Core を `#:project` で参照。消えうる)。
  強弱の声ごとの調整 (expressions §6.2) は別に続く。
0. **utau と sinsy の仕上げ**: utau の CI は 3 OS とも緑 (2026-11-28)。CVVC・英語 (X-SAMPA CVVC) は済んだ。残りの候補は音源の配布 (波音リツ)、英語の VCCV (筆音クミ)・ARPAsing、解析の disk cache (オーナーが選ぶ)。sinsy は push 後の CI (3 OS) と `macOS singing` (mac.yml、上の「Mac で最適に歌う準備」) を見る。sinsy の声はオーナーが聞いた (日本語に聴こえる)。拡張を F5 で動かし、
   Download a Voice に 2 つの申し出が出て NIT SONG070 が入り、Lily# から `sinsy/nitech_jp_song070_f001` で歌うことを見る
   (まだ画面で見ていない)。E の残り (cevio、acestudio、guide) はどれもオーナーの求めがあれば。
   ACE Studio は外から呼べる手段 (実験版の MCP・CLI) を出したので計画外から外した。
   **YAMAHA Omnivocal は入れられない** (2026-11-29 に調べた。Cubase LE 16 付属、`C:\Program Files\Common Files\VST3\Omnivocal.vst3` 1.0.5):
   声 (`C:\ProgramData\Yamaha\Omnivocal\voicebanks`) は暗号化されていて、VST3 として呼ぶしかない。ところがプラグインは
   ホストを確かめ、対応外の DAW では「Omnivocal is designed for specific environments and is currently not supported in this DAW」
   と断る (バイナリ内の文言)。歌詞も Cubase のノートの Text 属性から受け取る。Cubase のふりをして動かすのは意図された制限を
   破ることになるのでしない。Yamaha が他のホストや API を開いたら考え直す。
   **初音ミクは今は入れられない** (2026-11-29 に調べた。この機械には入っていない): 初音ミク NT (Ver.2) の Piapro Studio NT2 は
   VST3・AU・単体のアプリだけで、外から呼ぶ API・CLI はない。Crypton は合成エンジン M9 を SDK にする「NTSDK (TBD)」を
   開発中 (ADC Japan 2026、C API・wasm・CLI のサンプル。B2B か B2C か、声が付くか、時期は未定)。出たら最有力のエンジン候補。
   中間の道は `.ppsf` (Piapro Studio の楽譜。VOCALOID 6 の `.vpr` も読む) を書き出して人が開く形だが、形式は非公開。
   ミクの声で学習した有志の DiffSinger・UTAU の声は Crypton の規約に反するので扱わない。
   NNSVS は計画外、
   楽器は Cantoria の範囲外 (調べたものは `docs/instruments-2026-11-28.md`) (どれも 2026-11-28、roadmap E)。
1. **韓国語の友人の答えを待っている** (ユーザーは韓国語も中国語も話せない)。聞き取りのページと答えの読み方は
   `docs/listening-2026-11-21.md`。答えが届いたら、そこの表で「今」が選ばれたかを見る。K1・K8〜K11 は調査の後に読みを変えた。
   **中国語の答えは届いた (2026-11-27)**: Z2・Z3・Z5 は「今」が選ばれた。Z1・Z4・Z6・Z7 は区別がつかなかった。
   文字の上の読みは 7 つとも正しい。詳しくは同じファイル。その 4 つを Qixuan で描き直した二回目のページを出した
   (2026-11-27)。答え (`[Cantoria 中文读音答案 第二次]`) を待っている。どちらが「今」かは同じファイルの表。
2. roadmap C の残り: 韓国語の語ごとに決まる変化 (발병 발뼝 の濃音化、꽃잎 꼰닙 の ㄴ添加、語尾と同じ形で始まる語)、
   表にない中国語の語 (どれも今は `phonemes` で楽譜側から直せる)。C・D はこれで区切り。次の大きな段は
   F (どの機械でも歌える: 配れる声の調査、ライセンスが先) か E (sinsy などの新しいエンジン) で、どちらもオーナーが選ぶ。
3. ~~オーナーの耳を待っている: `bend` の試行~~ **オーナーの耳: スムーズに歌えている** (2026-11-28)。形は今のままでよい。
4. **F の仕上げ**: Download a Voice… は VS Code の中でオーナーが試して通り (2026-11-26)、0.6.0 に入って出た。
   残るのは F の *done when* (何も入っていない機械で Marketplace から拡張を入れて 10 分で歌う) をまっさらな機械で見ることだけ。
   - 終声と次の子音の音変化 (鼻音化・激音化・流音化・濃音化) は入れた (`KoreanPhonemizer.Meet`、標準発音法 12・17〜20・23 項)。
     友人の答えより前に入れたので、K9・K10 は今は「もう一方」と同じ読み。

## 最初に読むもの

- `docs/roadmap.md` — 何をどの順で、なぜ。各段に *done when*。
- `docs/design.md` — Cantoria が何か、契約 (楽譜の形)、エンジンごとの設計。
- `editors/vscode/CHANGELOG.md` — 版ごとの変更。一番上の節がリリースノートになる。
- `THIRD-PARTY-NOTICES.md` — 取り込んだデータ・コードと、その条件。データを足したらここに書く。

## セッションの終わりの義務 (ユーザー決定、2026-11-21)

各セッションの終わりに、**次は会話を続けるほうが有利か、コンテキストをクリアして新しい会話で次に着手する
ほうが有利か**を、理由を添えて報告する。判断の材料:

- 次の作業が、この会話の中にしかない知識 (未記録の調査結果、試行錯誤の経緯) に頼るか。
- 会話が長くなり、要約や古いツール出力で文脈が劣化していないか。
- docs (このファイルと上の「最初に読むもの」) が現状に追いついていて、新しいセッションがそこから始められるか。

クリアを勧めるときは、その前に、会話の中にしかない知識を docs に書き出しておく。

**判断を「クリア」に偏らせない** (Shosa で同じ義務を負ったときの教訓):

- **docs に書き出したことは、クリアする理由にならない。** 書き出しは、クリアしても失うものを減らすだけ。
  クリアする理由は、続けると損をすること (文脈の劣化、要約で失われた細部、次の作業と無関係な大量の出力) だけ。
- **続ける利点を必ず数える**: 次の作業に要るコードやファイルを、この会話でもう読んでいるか。
  ユーザーが決めることへの答えを待っていて、答えが来ればすぐ実装に入れるか。
- 会話が短く、要約がまだ起きておらず、次の作業がいまの作業の続きなら、**続けるのが既定**。
- 報告では、続ける利点とクリアの利点を両方挙げてから結論を言う。

## リリースの手順

1. 版を上げる: `editors/vscode/package.json`、`package-lock.json` (2 か所)、`src/Cantoria.Cli/Cantoria.Cli.csproj`、
   `src/Cantoria.Core/Cantoria.Core.csproj`。**`npm version` は使わない** (package.json の空白を百数十行書き換える)。
   該当行だけを置き換える。
2. CHANGELOG の `## Unreleased` を `## X.Y.Z` に。節の中に空行を入れない。
3. 試験 (下)。`tools/pack-extension.ps1 -Out <scratch>` で VSIX が作れることを見る。
   **sinsy 以後 (2026-11-28)**、手元では win-x64 しか作れない (Linux・macOS・Windows ARM64 の `cantoria_sinsy` はその機械でしか
   ビルドできず、pack-extension.ps1 はそれがない VSIX を断る)。4 つ (win32-x64・win32-arm64・linux-x64・darwin-arm64) は
   `release.yml` を手で (workflow_dispatch) 動かして見る (入力なしなら試験と pack だけで、何も公開しない)。
4. ユーザーが push する。**CI が 3 つの OS で緑になってから**ユーザーがタグを push する (`release.yml` が動く)。
5. **Marketplace は同じ版を二度と受け付けない。** ジョブの途中で止まったら `release.yml` を手で
   `publish_targets` 付きで動かし、残りのターゲットだけを出す。ただし「accepted but is not listed after 30 minutes」で赤なら、
   出し直す前に Marketplace の API で並んだかを見る (0.7.0 の darwin-arm64 は 30 分を過ぎてから並んだ):
   `POST https://marketplace.visualstudio.com/_apis/public/gallery/extensionquery`、body
   `{"filters":[{"criteria":[{"filterType":7,"value":"yotsuda.cantoria"}]}],"flags":3}`、`versions` の `version` と `targetPlatform`。VSCE_PAT は 2027-10-16 に切れる。
6. 出せたかは `gh run view <id> --log` の `0.X.Y <target> is listed` 3 行と `gh release view vX.Y.Z` で見る。
   各ターゲットが listed になるのを待つので、全体で 30 分ほどかかる。

## 作業の決まり

- **push もタグもユーザーがする。** こちらはコミットまで。
- 試験: `dotnet test tests/Cantoria.Tests -c Release` と、`editors/vscode` で `npm test`。
- 拡張を F5 で動かす: VS Code で `editors/vscode` を開く。`.vscode/` は `.gitignore` にあるので `launch.json` (type
  `extensionHost`、preLaunchTask `npm: compile`) は手元にしかない。無ければ作る (2026-11-26 に初めて作った)。
  同梱の program は `editors/vscode/bin/win-x64` (`tools/pack-extension.ps1` が作る)、無ければ設定 `cantoria.developer.program`。
- CI は Windows・Linux・macOS で走る。試験に Windows のパスを書くと Linux と macOS で落ちる (`/` で書く)。
- 試験で sinsy・utau を歌わせるには先に `tools/build-native.ps1` (Visual Studio の C++ が要る) と `CANTORIA_SINSY_VOICE`。
- 声は `C:\Tools\voices` (TIGER、Nishiren、vocoder の nsf_hifigan)、sinsy の声は `C:\Tools\sinsy`。NEUTRINO と VOICEVOX の場所は VS Code の
  設定 `cantoria.*` にある。CLI で描いて確かめるとき:
  `src/Cantoria.Cli/bin/Release/net10.0/cantoria.exe sing score.json --voice diffsinger/Nishiren --voices-dir C:\Tools\voices --output x.wav`
  (この Release ビルドは DirectML なしで CPU で歌う)。
- ソースに見えない文字を置かない。`ChinesePhonemizer.Toneless` の ü は分解形 (u + U+0308) で、書き直したときに
  合成形になり壊れた。今は `"u\u0308"` と書いてある。
- 生成した表 (`pinyin.txt`、`pinyin-phrases.txt`) は手で直さない。生成スクリプト (`tools/`) を直して作り直す。
- コミットの文は英語で、変わったことを文で言う (既存の履歴に合わせる)。
