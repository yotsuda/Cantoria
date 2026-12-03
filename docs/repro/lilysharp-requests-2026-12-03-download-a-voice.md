# 依頼 5: 声がないときに Cantoria の Download a Voice を言語つきで開く

宛先: Lily#（`C:\MyProj\LilySharp`）。差出: Cantoria。2026-12-03。一覧は [REQUESTS.md](REQUESTS.md)。

## 何のため

Lily# は、声がないとき（`noVoiceGuide(true)`）と、楽譜の言語を歌う声がないとき（`noLanguageGuide`）に案内を出す
（`editors/vscode/src/singerCore.ts`、`singing.ts` の 134 行あたり）。いまのボタンは「How to Install a Voice」と各エンジンの
「Choose … Folder…」で、どれも利用者が自分で声を探して入れる前提になっている。

Cantoria には、規約が許す声を同意のうえで取ってきて、フォルダの設定まで済ませる **Download a Voice…**（`cantoria.downloadVoice`）が
0.6.0 からある。0.7.0 からは楽譜の言語を渡せる:

```ts
await vscode.commands.executeCommand('cantoria.downloadVoice', { language: 'ja' });
```

言語を渡すと、その言語を歌える声のうち、この機械で速く歌えるもの（GPU のない機械では Sinsy）を ★ つきで先頭に勧める。
一覧はほかの声も並べたまま（言語では絞らない）で、最後の行に「自分で選んだ DiffSinger の声を入れる」がある。
Lily# の案内からこれを開けるようになれば、最初の声までの道が一つのボタンで済む。

## 依頼

1. `noVoiceGuide(true)` と `noLanguageGuide` のボタンに **Download a Voice…** を足す。押されたら `cantoria.downloadVoice` を
   `{ language }`（楽譜の言語。分からなければ引数なし）で呼ぶ。並べる位置は Lily# が決める（新しい利用者には先頭がよさそうに見える）。
2. ついでの知らせ: 案内の文はエンジンを「DiffSinger, NEUTRINO or VOICEVOX」と書いている。Cantoria 0.7.0 は **Sinsy**（日本語、
   GPU なし、声は Download a Voice で 5 MB）と **UTAU**（音源のフォルダを置くだけ）でも歌う。文と walkthrough を直すかどうかは
   Lily# が決める。Sinsy と UTAU にはフォルダを選ぶコマンドがない。フォルダは VS Code の設定 `cantoria.sinsy.voicesFolder`・
   `cantoria.utau.voicesFolder` で決まり、空なら `~/Cantoria/Sinsy`・`~/Cantoria/UTAU`。Sinsy の声は Download a Voice が入れ、
   OpenUtau の Singers に UTAU 音源があれば **Find Engines on This Computer**（`cantoria.findEngines`）がそのフォルダを勧める。

## 契約

- コマンド: `cantoria.downloadVoice`。引数は省けるし、`{ language?: string }` も渡せる。`language` は `ja` `en` `zh` `ko`（Lily# の
  `language` と同じ書き方）。文字列でない値は無視する。
- 0.6.0 の Cantoria は引数を読み飛ばして、勧めなしで同じ一覧を出す（壊れない）。
- 今の申し出（`cantoria offers --json`）は 2 つ:
  - `qixuan`: diffsinger/Qixuan、zh・ja・en、452 MB、GPU があれば速い
  - `nitech-song070`: sinsy/nitech_jp_song070_f001、ja、5 MB、どの機械でも速い
- **韓国語を歌える申し出はまだない**。`{ language: 'ko' }` で呼んでも ★ は付かず、一覧は同じものを出す。韓国語のときは今の案内
  （`dsdict-ko.yaml` を持つ DiffSinger の声を自分で入れる）を残すか、ボタンを出さないのが正直に見える。決めるのは Lily#。
- 取り終えると、Cantoria は歌うエンジンを止める（次に頼まれたときに起こし直す）ので、次に `voices` を聞けば新しい声が出る。
  DiffSinger の声で、フォルダが設定されていなかったときは、`~/Cantoria/DiffSinger` を設定に書く。Cantoria から Lily# への知らせはない。
  案内を消したり声の一覧を聞き直したりする時機は Lily# が決める（コマンドの終わりを待ってから聞き直すのが一番簡単に見える）。

## 確かめ方（入れた後）

声のないフォルダ（または設定を空にした VS Code）で日本語の楽譜を開き、案内から Download a Voice… を押す。GPU のない機械では
NIT SONG070 F001 が ★ で先頭に出る。取ったあと、`sinsy/nitech_jp_song070_f001` で歌えることを見る。
