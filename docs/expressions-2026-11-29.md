# 歌詞に書く表情 — 語彙と文法の案 (2026-11-29)

オーナーの発案 (2026-11-29):「歌詞の表情は音符側に `@` で付けているが、歌詞の方に直接 `@` で指定できる方がいい」。
このファイルは、各エンジンが実際に何を受け取れるかを仕様と実測で確かめ、そこから語彙と文法を詰めたもの。
書きやすさの判断はオーナーから任された (2026-11-29、§5 の頭)。文法は Lily# のもので、Lily# への依頼
(`docs/repro/REQUESTS.md`) にする。

**NEUTRINO は 2026-12-16 にエンジンから外した** (design.md §3.1)。下の NEUTRINO の記述は、そのときまでの記録。

## 1. いまあるもの

Lily# の三層 (`LilySharp/docs/lyrics-singer-design.md` §11):

1. 何も書かない → エンジンに任せる。
2. **音楽の言葉**を音符に → 意味はエンジンによらず一つ。Cantoria が各エンジンに翻訳する。今は `@vibrato` と、
   ページに描かれる bend の記号 (`@scoop` `@plop` `@fall` `@doit` `@glissando` `@slide`)。
3. **エンジンの設定**を名前で → `@sing(breathiness 6)` (音符に。次の指定まで続く)、singer 行の `with breathiness 3`。
   Cantoria の `ISingParameters`。

今回増やすのは **2 の語彙**で、置き場所を **歌詞** にする。3 は細かく詰めたい人の道として残す。

## 2. 各エンジンが受け取れるもの (確かめた結果)

| エンジン | 受け取れるもの | 確かめ方 |
|---|---|---|
| DiffSinger | breathiness・voicing・tension・energy (variance の予測への足し算)、gender (key shift)、velocity (子音の速さ)、f0 (bend・vibrato は実装済み)。**声ごとに違う**: Qixuan = breathiness・voicing・gender・velocity (tension・energy なし)、Nishiren = breathiness・voicing・tension・gender・velocity、TIGER = gender・velocity だけ | 各声の `dsconfig.yaml` の `use_*_embed` (2026-11-29)。Cantoria の `DiffSingerSinger.Parameters` |
| VOICEVOX (歌) | `sing_frame_audio_query` の **f0・volume (フレームごと)・音素ごとの frame_length** を書き換えて `frame_synthesis` に渡せる。スタイル (ノーマル・あまあま・ツンツン・セクシー・ヒソヒソ・ヘロヘロ・なみだめ…) は呼び出しごとに 1 つ | **実測 (2026-11-29、0.26.2、ずんだもん 3003)**: f0 を 0 にした区間は周期性 0.96 → 0.25、ゼロ交差 3125 → 5360/s で**無声 (囁き) になる**。volume ×0.25 で −10.8 dB。f0 に揺れを足すとそのまま歌う。**歌の「ヒソヒソ」(3038) は周期性 0.84 で有声のまま** (音色が変わるだけで囁きではない)。**訂正 (2026-12-01)**: f0 = 0 の所は囁きではなかった。周波数で見ると 1.5 kHz とその倍音 (4.5k・6k・7.5k) だけの小さなブーン (−14 dB、相関 0.99)。「周期性 0.25」は測り方の誤り。VOICEVOX は whisper を歌えない |
| NEUTRINO v3 | 中間ファイル `.timing.lab` (音素の時刻)・`.f0` を書き換えて続きを走らせられる (Cantoria はもう timing を直して `--skip-timing` で続けている)。息・張りの入力はない。ダイナミクスの編集は調声支援ツールの最新版で削られた (melspec になったため) | 調声支援ツール v1.11 の README (ピッチ・タイミング・ビブラートの編集)、`NeutrinoSinger` の注記 (2026-11-12 の実測)。**f0 = 0 は囁きにならない** (2026-12-01 実測: 一番強い帯域が音符の 330 Hz のまま、有声 100%)。.f0 は float32 の Hz、10 ms ごと |
| Sinsy (hts_engine) | Cantoria が hts_engine を自分で回すので、生成した **lf0** を合成の前に書き換えられる。lf0 を無声にした所は雑音の励振 (MSD)。全域通過定数 alpha (今 0.55) で声道長 (gender に近い)。stream は MGC・LF0・LPF で **bap がない** = 息の混ざり具合は作れない | `nitech_jp_song070_f001.htsvoice` のヘッダー、hts_engine API の仕様。shim は今 lf0 に触っていない (要改修) |
| UTAU (Cantoria の WORLD) | 合成を全部 Cantoria が持つ: f0、非周期性 (息)、スペクトルの傾き (張り)、周波数の伸縮 (gender)、音量、子音の長さ | `UtauSinger` (WORLD の解析・合成) |

ついでに分かったこと: **今ある `@vibrato` と bend は DiffSinger と UTAU だけが歌っている**が、VOICEVOX (実測)・NEUTRINO
(f0 ファイル)・Sinsy (lf0) も f0 を書き換えれば歌える。表情の語彙と同じ仕組み (f0 の曲線) で全エンジンに広げられる。
**広げた (2026-12-01、`PitchEdit`)**: 全エンジンが vibrato と bend を歌う。オーナーの耳: NEUTRINO・VOICEVOX は「それで良い」、
Sinsy は whisper の か と な の前の吹き上がりを直した後「改善した」(2026-12-01)。測った (100 セントのビブラートの音高の幅 /
何も書かない音): Sinsy 1.54 / 0.24、VOICEVOX 1.56 / 0.36、NEUTRINO 1.07〜1.31 / 0.24〜0.36 半音 (NEUTRINO と VOICEVOX の声には
もともと 0.4〜0.6 半音の揺れがある。NEUTRINO は 100 セントで 1.9、200 セントで 3.7 と書いたとおり揺れる)。

## 3. 線の引き方

- **音符の `@`** = ページに描かれる記号。音の高さの動き (`@scoop` `@fall` `@glissando` …)、アーティキュレーション
  (`@accent` `@staccato` …)、`@vibrato`、強弱。器楽にも付き、描かれたものを歌い手は歌う
  (`singing-design.md` の bend の WHY と同じ理由)。**今のまま。**
- **歌詞の `@`** = 声だけの表情。ページに描かれないか、描かれても言葉にかかるもの (sotto voce、breathy …)。
  直すのは語なので語の所に書く — 音素の上書き `[/…/]` を音節に置いた理由と同じ。

一つのことを書く場所は一つ: 歌詞の `@` に音符の記号 (`@scoop`) を書いたら誤り、逆も誤り。どちらにも
「こちらに書く」と言う。

## 4. 語彙の案

選び方: (a) 歌の言葉として意味が一つに決まる、(b) **三つ以上のエンジンで歌える** (二つ以下は層 3 の設定で書けば足りる)、
(c) 声楽の譜面で実際に使う言葉があればそれ (sotto voce・breathy・ord. は現代の声楽譜で使う)。

### 4.1 声の状態 — 音節か verse のブロックにかかる

かかる範囲は 5 で決める (音節、またはブロック全体。持ち越さない)。同じ軸の語が二つ重なったら内側 (音節) が勝つ。
`@ord` はブロックの状態をその音節だけ外す。

| 語 | 意味 | 軸 | DiffSinger | VOICEVOX | NEUTRINO | Sinsy | UTAU |
|---|---|---|---|---|---|---|---|
| `@breathy` | 息まじり | 息 | breathiness↑ (なければ voicing↓) ○ ※TIGER ✗ | ✗ | ✗ | ✗ (bap なし) | ○ 非周期性 |
| `@whisper` | 囁き (無声) | 息 | voicing を最小 △ ※Qixuan・Nishiren | ○ f0=0 (実測) | ? f0=0 (未測定) | ○ lf0 を無声 | ○ |
| `@tense` | 張った・押した声 | 張り | tension↑ ○ ※Nishiren のみ | ✗ | ✗ | ✗ | ○ 傾き |
| `@relaxed` | 力の抜けた柔らかい声 | 張り | tension↓ ○ ※Nishiren のみ | ✗ | ✗ | ✗ | ○ |
| `@dark` / `@bright` | 暗い・明るい音色 (scuro / chiaro) | 色 | gender ○ (3 声とも) | ✗ | ✗ | ○ alpha | ○ 伸縮 |
| `@ord` | この音節はブロックの状態なしで (ordinario、声楽譜の「ord.」) | — | | | | | |

`@breathy`・`@tense`・`@relaxed` は (b) を満たさない (2 エンジン) が入れる (2026-11-29 に決めた): 歌の表情の代表で、
語の意味がはっきりしていれば書き手 (人も AI も) は迷わない。歌えない声は音節を指して言うので、黙って消えはしない。

### 4.2 その音節だけ — 一回きり

| 語 | 意味 | DiffSinger | VOICEVOX | NEUTRINO | Sinsy | UTAU |
|---|---|---|---|---|---|---|
| `@breathOut` | 語尾を息で抜く (音節の終わりが息に消える) | voicing を終わりへ下げる △ ※voicing の声 | ○ 終わりの f0=0 + volume を下げる | ? | ○ 終わりを無声 | ○ |
| `@crisp` | 子音をはっきり (長く) | velocity < 1 ○ (全声) | ○ 子音の frame_length を延ばす | ○ timing.lab | △ ラベルの時刻 (未確認) | ○ |
| `@kobushi` | こぶし (伸ばす音の中で短く音を回す) | ○ f0 | ○ f0 | ○ f0 ファイル | ○ lf0 | ○ |

`@kobushi` は音の高さの飾りだが、ページに描かれず歌だけのものなので歌詞側。`@scoop` (しゃくり) が音符側なのは
ページに描かれるから — 置き場所は「描かれるか」で決まる。

### 4.3 入れないもの (理由つき)

- **裏声 (`@falsetto`)**: どのエンジンにも入力がない。breathy + relaxed で似せるのは「別のものを裏声と呼ぶ」ことになる。
- **がなり・エッジ (`@growl` `@fry`)**: UTAU (WORLD で f0 の揺らぎと非周期性) でしか作れない。
- **強さの数値 (`@breathy(2)`)**: 最初は入れない。程度を詰めたいときは層 3 の `@sing(breathiness 6)` がある。
  語ごとの既定の量は Cantoria が決め、オーナーの耳で合わせる (ビブラートの試行と同じ進め方)。
- **VOICEVOX のスタイル (あまあま・ツンツン…)**: エンジン固有の声の名前で、音楽の言葉ではない。singer 行で声として
  選ぶもの (今の `"voicevox/…"` の名前の内)。

## 5. 文法の案

**決めた方針 (2026-11-29、オーナー「あなたも書く機会があるテキストだ。あなたにとっても書きやすく使いやすい文法に」)**:
書き手には AI もいる。AI が誤りやすいのは (1) 遠くで開いて遠くで閉じる状態 (閉じ忘れ、途中を書き換えたときに効いている状態の
読み違い)、(2) 数えること (かなの音節数)、(3) 同じことを書く場所が二つあること。だから:

- **見えない状態を持ち越さない。** かかる範囲は必ず目に見える構造で閉じる: **音節**か **verse のブロック `{ }`**。
  `@ord` まで続く案 (前の版) はやめた。
- 範囲は二段だけ。句にかけたいときは音節ごとに書く (`ゆ@breathy き@breathy や@breathy`)。長くなるが、音節を写しても
  動かしても意味が変わらず、差分にそのまま出る。句の範囲の書き方は、要ると分かってから足せる (足しても今の書き方は壊れない)。
- 数を書かせない (`@breathy(4)` のような音節数はない)。

```
LyricText  = { Word , [ '[' Reading ']' ] } , [ '[/' Phonemes '/]' ] , { '@' , ExpressionName } ;
LyricVerse = 'verse' , … Integer … , { '@' , ExpressionName } , '{' , { LyricMeasure } , '}' ;
```

- **音節の最後**、読み・音素の後に付ける: `ゆ@breathy`、`漢[かん]@whisper`、`병[/pp.y.eo.NG/]@crisp`。
  順が違えば誤りで、正しい順を言う (`@` の後に `[` が来た、など)。
- 連ねる: `き@whisper@breathOut`。音符の `@` の連ね方と同じ。
- **音節の語はその音節だけ**。メリスマで音節が何音もまたぐときは、その全部 (`@breathOut` は最後の音の終わり)。
- **ブロックの語はブロック全体**: `verse 2@whisper { … }` — 2 番を全部囁きで。ブロックを持たない歌詞の行には、その行の頭
  (`lyrics … sings lead@whisper { … }` の形。正確な位置は Lily# が決める)。**決まった** (オーナー、Lily# `efb85b1af`、2026-12-01):
  `lyrics` の語にくっつける `lyrics@whisper words { … }`。トラック → verse → 音節の順に内側が勝つ。Lily# の歌詞トラックは名前が必須
  (`lyrics words { … }`、`3c61ac177`)。
- 重なり: 同じ軸なら音節が勝つ (`verse 2@whisper { … こ@breathy … }` の「こ」は息まじり)。`き@ord` はブロックの状態を
  その音節だけ外す。軸の違う語は重なる (`@whisper` のブロックの中の `@crisp`)。
- 単語の途中の音節 (`Twin- kle`) にも付く。音節ごとに書く。
- `@` で始まる語や `@` を含む語を歌詞として書きたいとき: 引用符で囲む (Lily# の文字列と同じ扱いにするのが自然。
  Lily# 側で決める)。
- 知らない語・音符の記号 (`ゆ@scoop`) は誤り。エンジンが歌えない語は、その音節を指して一言 (層 2 の約束:
  「できないエンジンは書き手に伝える」)。歌は止めない。

**ページには描かない** (まずは)。描くなら、状態の語は歌詞の上に小さく斜体で (`breathy` … `ord.`)、声楽譜の書き方。
これは後で決めればよい。

## 6. Cantoria の契約 (2026-11-29 に作った。`src/Cantoria.Core/Expressions.cs`)

- 楽譜の音符に `"expressions": ["breathy", "crisp"]` (`SungNote.Expressions`)。**音節の音符 (歌詞のある音符) に**、
  その音節に効いている語を全部載せる。verse のブロックの語は Lily# が各音節に配る (続く範囲の解決は呼び手。
  `@vibrato` と同じく、契約は「この音符をどう歌うか」)。メリスマの音符へは Cantoria が広げる (`Expressions.Resolve`)。
  音素の上書き `phonemes` と同じ置き方。大文字小文字は問わない。
- `Resolve` が: 知らない語を言って捨てる、同じ軸の二つは後に書いた方を歌い言う、`kobushi` を音節の最初の音符の
  bend にする (bend が書いてあればそちらを歌い言う、0.3 s 未満の音符では言って捨てる)。
- 量は時間の曲線 (`Expressions.Frames`、0〜1): 声の語は音節の 0.08 s 前 (子音) から終わりまで、0.05 s で出入りし、
  0.35 s 以下の休みを挟む同じ語はつながる。`breathOut` は音節の最後の 1/3 秒 (音節の半分まで) で 0→1、release まで。
  `crisp` は音節の頭 (子音) の前後。
- 層 3 の設定 (`breathiness 6`) と重なったら**足し合わせる** (前の版の「設定が勝つ」はやめた: `SingCurves.Resolve` は
  一度でも書かれた名前を全音符に配るので、勝たせると表情がどこでも消える)。
- 声が歌える語は `ISingExpressions.SungExpressions`。CLI の `serve` の `parameters` の答えに `"expressions": [...]` として
  載る。Lily# はこれで「この声は `@breathy` を歌えない」を音節に出す (`singProblems` と同じ道)。Cantoria 自身は歌う
  ときに、歌えない語を声ごとに一度だけ言う (`Expressions.TellUnsung`。音符の番号は句ごとに変わるので入れない)。
- 句のキャッシュの鍵に語を入れた (DiffSinger、PhrasedSinger)。**ついでに直した**: PhrasedSinger (UTAU が通る) の鍵に
  vibrato と bend が入っておらず、bend だけを変えた句がキャッシュの古い音で返っていた。

各エンジンの今:

| エンジン | 歌う語 | 訳し方 (量は試行、耳で合わせる) |
|---|---|---|
| DiffSinger | 声の入力しだい (`SungExpressions`)。Nishiren は全部、Qixuan は tense・relaxed 以外、TIGER は dark・bright・crisp・kobushi | breathy: breathiness +12 dB・voicing −4 (breathiness がなければ voicing −8)。whisper: voicing −40・breathiness +20。breathOut: voicing −30・breathiness +10 (尾で)。tense/relaxed: tension ±5。bright/dark: gender ±0.35。crisp: velocity ×0.65。kobushi: bend |
| UTAU | 全部 | breathy: 非周期性を 1 へ 50 % 寄せる。whisper: 非周期性 1・無声。breathOut: 尾で 85 % 寄せ、最後は無声。tense/relaxed: 包絡を ±3 dB/oct 傾ける (フレームの電力は保つ)。bright/dark: 包絡を周波数方向に ±1 半音動かす。crisp: 子音 (CV の頭) を +4 dB。kobushi: bend |
| VOICEVOX | breathOut・crisp・kobushi (2026-12-01) | query を書き換える (`PitchEdit`)。kobushi・vibrato・bend は f0 に足す。breathOut は volume を尾で 0.3 まで下げる (息にはならない)。crisp は子音の frame_length を 1.6 倍 (30 ms 以上) にし、前の音素から取る (`note_id` で音節を探す)。whisper は歌えない (§2 の訂正) |
| NEUTRINO | breathOut・crisp・kobushi (2026-12-01) | 3 段に分けて走らせる: timing だけ → crisp の子音を .timing.lab で延ばす → f0 だけ → .f0 に kobushi・vibrato・bend → 音。breathOut は音を尾で下げる。whisper は歌えない |
| Sinsy | whisper・breathOut・kobushi (2026-12-01) | shim が lf0 を合成の前に書き換える (whisper と breathOut の尾は無声 = 雑音の励振)。crisp はない (時刻は HMM が決める) |

**測った (2026-11-29、雪やこんこの 2 句目にだけ語、1 句目と plain の 2 句目と比べた。周期性は 0〜1 で 1 が有声)**:
Nishiren — plain の 2 句目は −19.1 dB・周期性 0.98。breathy −21.6 dB・0.94。whisper −31.0 dB・**0.25** (最初の
voicing −12・breathiness +4 では −30 dB で 0.95 = 小さくなっただけで有声のまま、−40・+10 で 0.25 だが −40 dB。今の値で
plain より 12 dB 下)。tense はゼロ交差 1341 → 1948/s、relaxed 509/s。kobushi はこん で +130 セントまで回る。
重音テト (UTAU) — plain 0.98。breathy 0.76、whisper 0.33、tense のゼロ交差 2081 → 3243/s、relaxed 1547/s、
breathOut の最後の「こ」0.85、kobushi +110 / −40 セント。dark・bright はどちらの声でも差が小さい (耳で)。
聞き比べ用 `scratchpad\expr\{nishiren,teto}-{語}.wav` (消えうる。楽譜は同じ所の `{語}.json`)。

### 6.1 強弱も同じ入力を動かす (2026-11-30、`src/Cantoria.Core/Dynamics.cs`)

強弱 (`level`・`levelEnd`) は `SungLevels` が歌った後に音量を掛けるだけだった。今は声そのものも変わる: f は張りを増し息を減らし、
p は息を混ぜ張りを緩める。音量の掛け算は残す。Lily# の変更は要らない (今送っている level で効く)。

- 目盛り: Lily# の level は (velocity / 90)²。mf (86) を 0、ff (102、mf から +2.96 dB) を 1、pp (62、−5.68 dB) を −1 とする
  (`Dynamics.Of`)。level のない音符も mf (声そのまま。SungLevels では 1 で、mf より 0.8 dB 大きいが、声は変えない)。
  ±1.5 で止める (fff ≈ 1.3、ppp ≈ 1.5)。0.01 未満は mf (Lily# は 4 桁に丸めて送る)。
- 曲線 (`Dynamics.Frames`): 音符の level から levelEnd へ、休みは前の値を保ち、最初の音符の前はその音符の値、0.12 s の移動平均。
- 量 (ff で / pp で、仮):

| エンジン | f (1 で) | p (−1 で) |
|---|---|---|
| DiffSinger | tension +1、breathiness −1 dB、voicing +0.5 dB (energy +1 dB、持つ声はまだない)。2026-12-01 までは +4・−4・+2・+4 (下の §6.3) | tension −3、breathiness +8 dB、voicing −3 dB |
| UTAU | 包絡の傾き +0.8 (× 3 dB/oct、電力は保つ)、非周期性を 30 % 減らす | 傾き −0.7、息を 10 % 寄せる (2026-12-01 までは 30 %) |

  声が持つ入力だけが動く: Nishiren は tension・breathiness・voicing、Chiaki は tension・breathiness、Qixuan は breathiness・voicing、TIGER はなし。
- **張りの足し算は ±6 で止める** (表情と強弱と合わせて。層 3 の設定は別): Chiaki は tense (+5) なら歌うが、ff と重なった +9 で
  声が崩れた (RMS −28.5 dB、ff だけなら −17.5)。止めた後は −19.6 dB。
- 句の鍵に level を入れた (DiffSinger、`PhrasedSinger`)。PhrasedSinger は中の歌い手が `ISingDynamics` (UTAU) のときだけ
  (NEUTRINO・VOICEVOX・Sinsy は強弱で声が変わらないので、強弱だけ変えた句を歌い直さない)。

**測った (2026-11-30、雪やこんこ 2 句、全音符同じ強弱)**。RMS は鳴っている所の dB、ゼロ交差は毎秒、高域は一次差分の RMS ÷ RMS (dB):

| 声 | pp | mf | ff | pp + breathy | ff + tense |
|---|---|---|---|---|---|
| Nishiren | −27.0 dB・714・−23.0 | −18.4・1115・−20.5 | −13.4・1535・−18.2 | −29.4・1526・−14.9 | −14.9・1598・−18.2 |
| Chiaki | −25.6・1039・−24.1 | −19.3・1188・−23.7 | −17.5・1503・−19.2 | −22.7・1442・−18.1 | −19.6・1695・−18.4 |
| 重音テト (単独音) | −19.8・1560・−18.2 | −14.0・1703・−16.4 | −12.7・2619・−12.0 | −19.8・1718・−18.2 | −15.0・5602・−6.5 |

音量の掛け算は mf → ff が +3 dB、mf → pp が −5.7 dB。DiffSinger は声自身もそちらへ動く (Nishiren の ff は +5 dB、pp は −8.6 dB)。
重音テトの ff + tense は傾きが 1.8 になり、ゼロ交差が 3 倍・高域 +10 dB で、たぶん硬すぎる (耳で。UTAU の傾きにも上限が要るかもしれない)。
聞き比べ: `scratchpad\listen\index.html` (この会話の scratchpad、消えうる。§6 の `expr` の wav も写して一緒に並べた)。楽譜と作り方は
同じ scratchpad の `dyn\make.ps1` (pp・mf・ff・cresc・pp-breathy・ff-tense の JSON を plain.json から作り、3 声で歌う)。

### 6.2 声ごとに効き方をそろえる試み（2026-11-30〜12-01、やめた。§6.3）

**オーナーの耳 (2026-11-30、§6.1 の量)**: 「おおむね良い。声によっては効果がなかったり、大きすぎて元の声と違う声になって
いるようなのもあるけど、全部の声に対して細かく微調整するのは大変」。**どの声のどちら (pp・ff) かはまだ聞いていない** —
次はまずこれを聞く (この答えが物差しを選ぶ正解になる)。

**決めた方針 (オーナー、2026-11-30)**: 声ごとの反応は測る。この機械の既知の声は今測って表にハードコードし、未知の声は実行時に
一度測って実行 PC にファイルで残す (CLI は `%LOCALAPPDATA%\cantoria\dynamics-response.json`、`DiffSingerOptions.ResponseFolder`)。
Sonada のように毎回 CLI を起動する呼び手でも払うのは初回だけ。

試したこと (どれも DiffSinger。量は §6.1 の Nishiren の量を基準にして、他の声をそろえる):

1. **声が自分で動かす幅 (variance 曲線の 10〜90 パーセンタイル) に比例させる** (第 2 版、聞き比べのページに載せた)。
   - 曲の句で測ると同じ声でも 2 倍揺れる (Nishiren の breathiness 8.4 と 13.8、Qixuan の voicing 24 と 12)。
     決まった較正の句 (あいうえお×3 + あ を C4 から 5 度上下、0.5 s ずつ) なら 3 回で 1 割以内:
     Nishiren 息 8.0・voicing 5.2・張り 3.4、Chiaki 息 4.6・張り 3.0、Qixuan 息 10.9・voicing 8.4。
   - 第 1 版との違いは小さかった (Chiaki の pp の息が約半分になるくらいで、測った値はほぼ同じ)。
   - **Qixuan の pp はほぼ囁きになる** (−35.6 dB、ゼロ交差 3142。強弱なしは −25.1 dB・1541)。第 1 版の量でも 2312、
     voicing を半分にしても 2545。Qixuan は足した息への反応がもともと大きく、「幅」ではそれが分からない。
   - 張りの上限は「幅の 2 倍」が筋が通る (Chiaki は +5 で歌い、+9 で崩れた。幅 3)。これは残してよい。
2. **反応を acoustic のメルの変わり方 (mf との差の平均 dB) で測る**: 乱数だけで約 3 dB 動く (mf を 2 回歌って差し引く)。
   安定はする (同じ声で 2.79 と 2.84) が、Qixuan の pp を Nishiren より小さい (3.0 対 5.0) と言う = 逆。
3. **vocoder まで通して波形で測る** (周期性・明るさ・音量の変化を一つの大きさに。周期性 0.1 を 2 dB と数える):
   安定するが、これも Qixuan の pp を小さいと言う (Nishiren 5.1、Chiaki 6.1、Qixuan 4.1 dB)。周期性はほとんど動かない
   (0.99 → 0.95。息の雑音は高域だけで、既知の f0 で測る自己相関では拾えない)。
   **違いは大きさでなく向き**: Nishiren・Chiaki の pp は暗く小さくなる (明るさ −3.7・−5.7 dB) が、張りの入力のない
   Qixuan の pp は息の雑音で明るくなる (+3.1 dB) = 囁きに聞こえる。

UTAU は録音が一つの強さなので測る手がかりがない。量は固定のまま、表情と強弱を合わせた傾きを ±1.2 で止めた
(重音テトの ff+tense のゼロ交差 5602 → 3518)。これもブランチにある。

ブランチの中身 (main に入れていない): `DynamicsResponse.cs` (較正・波形の測り方・既知の表 (空)・保存)、`DiffSingerSinger` の
測るだけの道 (`Measuring`、`ResponseOf`)、UTAU の傾きの上限、`ResponseFolder`。量は §6.1 の値に `LoudScale`・`SoftScale` を掛ける形。
**基準値 (`ReferenceLoud/Soft`) は仮の 1 のままで、そのまま入れると量が狂う。**

次の一手の候補: オーナーの答えで「効かない・効きすぎ」の声が分かったら、それに合う物差しを選ぶ。たとえば向きを含めて
「pp で囁きに寄りすぎない」を周期性ではなく高域の雑音の割合 (HNR の類) で上限にする、など。
聞き比べのページ (scratchpad、消えうる): `C:\Users\ytsud\AppData\Local\Temp\claude\a23c98a2af3475fc\7949e885-1d80-401f-83a7-ef2e9b85fe6b\scratchpad\listen\index.html` (第 2 版・第 1 版・表情)。

### 6.3 オーナーの答え (2026-12-01、第 1 版の pp・ff を聞き直して)

- 「どの声も、ff にすると声の特徴が失われがちで、がなった聴きづらい声になる」。「pp は小さい声になる効果が良く出ている」。
- 「ff は、ユーザーが音量を大きくする意図で書くけど、音量以外の効果が強く出るのは良くない」。「ff の効果はもっと小さめにして、
  音量を少し大きくするだけの方がよさそう」。張った声は `@tense` と書いたときに出ればよい (「tense の効果はこれでいいのかも」)。
- 重音テト: 「もともと表現力が貧弱な声だから、あまり効果をかけなくてもいい」。pp は「breathy なノイズの多い音」、
  ff は「mf からそれほど変化がないから、これはこれで良い」。

**直した (2026-12-01)**: DiffSinger の f の量を約 1/4 に (§6.1 の表)。UTAU の p の息を 0.3 → 0.1 に。UTAU の f はそのまま。
音量の掛け算 (ff +3 dB) は前のまま。聞き比べ (第 3 版、Qixuan も入れた): この会話の scratchpad の `listen\index.html`
(`C:\Users\ytsud\AppData\Local\Temp\claude\a23c98a2af3475fc\6239b5b1-8400-49ed-8add-be9206a6f594\scratchpad\listen`、消えうる。
作り方は同じ folder の `make-v3.ps1`、楽譜は §6.1 の `dyn` の JSON)。

**§6.2 の声ごとにそろえる試みへの意味**: 答えは「ff は声ごとに強すぎる」でなく「どの声でも ff は声を変えすぎ」、pp は
どの声でも良い、だった。ff を音量中心にしたことで、声ごとに測ってそろえる必要はほぼなくなった。残る問いは Qixuan の pp
(§6.2 で囁きに寄ると測った。第 1 版のページには Qixuan がなく、オーナーはまだ聞いていない)。ブランチ `wip/dynamics-response` は
その答えしだいで捨てるか、Qixuan の pp だけのために一部を使う。

**オーナーの耳 (2026-12-01、第 3 版)**: 「Qixuan の ff と ff+tense は効果がほとんどわからない。そういう声なのかもしれない。
あまり声ごとに固有の調整を入れたくはないし、このままでも良いかも。ほかの声も、だいたいこのくらいで良い」。→ **第 3 版の量で決まり**。
(Qixuan は tension の入力がないので `@tense` は歌えない語で、ff も息と voicing が少し動くだけ = ほぼ音量の差。)
fff は目盛り約 1.3 で、音量はさらに約 1 dB、声の変化は ff の 1.3 倍。**声ごとにそろえる試みはしない** (ブランチ `wip/dynamics-response` は
オーナーの指示で消した、2026-12-02。中身は §6.2 に書いたとおり)。

## 7. 進め方

1. ~~オーナーが語彙と文法を決める~~ → 書きやすさは任された (2026-11-29)。語彙 (4) と文法 (5) はこの版で決めた。
   変えたいところがあればオーナーが言う。
2. Cantoria で契約に `Expressions` を足し、DiffSinger (Nishiren: 全部の軸がある) と UTAU で歌い分けを作る。
   オーナーの耳で量を決める。
3. Lily# へ依頼 (REQUESTS.md の 4)。
4. 残りのエンジン (VOICEVOX・Sinsy・NEUTRINO) へ広げる。ついでに `@vibrato` と bend も f0 で全エンジンへ。

## 8. GRAMMAR_FOR_LLM に載せる形 (Lily# への依頼に添える)

```
Expressions on lyrics (voice only; the page draws nothing). Glue them LAST on a syllable, after
its [reading] and [/phonemes/]:  ゆ@breathy  漢[かん]@whisper  heart@crisp  き@whisper@breathOut
A syllable's word covers that syllable only (all notes of a melisma). To cover a whole verse,
write it on the verse:  verse 2@whisper { … }.  A syllable inside overrides the same kind;
き@ord sings that syllable without the verse's. Nothing carries on past its syllable or block.
Voice:  @breathy @whisper | @tense @relaxed | @dark @bright      (one of each kind at a time)
Once:   @breathOut (the end fades into breath)  @crisp (clear, longer consonant)  @kobushi
Pitch marks (@scoop @fall @glissando @vibrato …) stay on NOTES: they are drawn on the page.
For an exact amount, an engine's setting on a note: c4@sing(breathiness 6).
A voice that cannot sing a word says so at the syllable, and sings the rest.
```
