# Changelog

All notable changes to Citiz. The format follows [Keep a Changelog](https://keepachangelog.com/);
versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Fixed

From the reverse evaluation of December 2026
([`Docs/Audits/2026-12-reverse-evaluation.md`](Docs/Audits/2026-12-reverse-evaluation.md)).

- **`main` could not build or publish** since 14 December 2026, because of a known vulnerability in
  `Microsoft.Extensions.Validation` 10.0.14. The packages are on 10.0.16, and Dependabot no longer mixes a
  security patch with a move to the next major version (#23).
- **An officeholder's name stops being stated once the date it can change has passed.** Entries in
  `dynamic-answers.json` can carry `changeExpectedOn`; the learner is told 60 days ahead, and from that
  day, until someone verifies the entry again, the app shows who was last verified, links the official
  page and does not grade against the old name. Recorded for the new Congress (January 3, 2027) and the
  next inauguration (January 20, 2029) (#24).
- **Progress is never deleted without a word.** Progress that cannot be read is set aside and comes back
  when it can be; two open tabs keep what each one practised; a full or blocked store is announced; and
  *Restore from a file* loads what *Download my progress* saved. Safari users outside the home screen are
  told that Safari deletes what a site stored (#25).
- **The streak, the week, the passport and "due for review"** count the days that were practised and the
  questions of the learner's test, not the last time each card was seen nor the vocabulary words (#26).
- **The copy on the device is used when the server answers with an error or never finishes**, not only
  when there is no network. The service worker has tests now (#27).

Nine must-fix items from an independent pre-release audit of `main` (4 October 2026), which checked
the content against USCIS sources (all correct) and then the way the app grades it (not correct).

- **The checker accepted wrong answers that contained the right words.** "The Vice President" was
  "Correct" for Commander in Chief, "non-citizens" for who can vote, "Theodore Roosevelt" for the WWII
  president, "2 or 6 years" for a Senator's term, "not the Constitution" for the supreme law, and a bare
  "18" for the 26th Amendment. `AnswerMatcher` now accepts a response only when an accepted answer
  appears in it whole and in order and every other word is filler, a lead-in ("I think it is…") or an
  echo of the question; a negation, a second number or any other extra word makes it at best *Close*.
  Number words are read as numbers ("twenty-five" is not "five"; "27", "twenty-seven" and "27th"
  compare equal), and a numeral in parentheses stands alone only when the answer is that number. The
  tests that locked the old behaviour in were replaced; a corpus of the audit's cases runs against both
  shipped banks, as does the check that every official answer, typed as printed, is still accepted.
- **"Name two / three / five" accepted one item.** Thirteen questions (six on the 2008 test, seven on
  the 2025 test, among them 65/20 question 126) carry `requiredCount` in the content; the schema and
  validator enforce it from the prompt, the checker counts distinct items and says "this question asks
  you to name three", and these questions are no longer presented as multiple choice.
- **Multiple choice marked official answers wrong.** "Civil War" was graded wrong next to "the Civil
  War", "The President" wrong for "Who vetoes bills?", and the current officeholder offered as a wrong
  option for the office they hold. Distractors now go through the checker (anything it would accept or
  call close is excluded), officeholder names are never distractors, and a sweep test builds every
  question of both banks forty times to prove it.
- **Close calls are the learner's to judge.** When the checker says *Close* ("Did you mean…?"), practice
  and the practice test now ask whether that is what you meant before recording anything, instead of
  counting it wrong, so stricter grading does not produce false failures.
- **Every audio feature threw in the Android, iOS and Windows apps.** `AppDataAudioPackStore` was
  registered as a singleton and captured a JavaScript runtime that is never attached to the WebView,
  so Listen, word chips, dictation, clip playback and pack delete all failed with an error banner. It
  is scoped now, and `AudioService` falls back to the device voice if a player cannot be reached.
- **Wrong rules shown as fact.** The 65/20 checkbox now says "on the date I filed Form N-400", as
  USCIS requires (all seven languages, both READMEs); "the interview is in English" now explains the
  50/20 and 55/15 exemptions and the interpreter; Home shows a 65/20 learner the 10/6/5 rules and
  "x of 20" instead of the standard numbers, and vocabulary words no longer count as questions mastered.
- **Arabic interface reordered the English answers.** Official questions, answers, options and the
  answer box are isolated left-to-right (`[lang="en"]`), so "The President (of the United States)"
  reads as USCIS prints it.
- **Offline never worked on the live site.** The Pages deploy rewrote `index.html` after its integrity
  hash was recorded, so the service worker refused to install. The deploy now rehashes the page; the
  worker also takes over on the next load and fetches content and translations network-first, so a
  corrected answer reaches an installed app without waiting for every tab to close.
- **"Delete everything" left audio packs on the device.** It removes them now.

### Changed

- **The audio host keeps no access log for audio packs.** `peopleworksservices.com/citiz-audio/` is
  excluded from the server's access logs and every log there is deleted after 30 days, so
  `PRIVACY.md` now says no record is kept of which IP downloaded which pack, and the store privacy
  forms can answer "no data collected". The host publishes the same at
  <https://peopleworksservices.com/privacy.html>; `tools/audio/README.md` says how to do it on
  another host.
- **Store readiness.** The .NET MAUI template icon, splash, `dotnet_bot.svg` and unused OpenSans font
  are gone; the apps carry the Citiz shield and star on the brand navy. `PRIVACY.md` is a store-grade
  privacy policy (maintainer, contact, effective date, every stored item including the name, theme,
  interview date and 65/20 flag, operating-system backups, the audio host and its logs, how to delete)
  and the app links to it from About and Settings.
- **Public claims brought in line with the code.** The READMEs no longer say the practice test is
  "scored exactly like the real one" (it stops by the real test's rules and is checked by a
  deterministic matcher), that the app "works offline" (until the deploy fix above is verified live),
  that the filing date is "the only thing Citiz ever asks", or that the content worker flags changes on
  its own (it runs on demand). Settings and privacy strings say "this device" rather than "this
  browser", which was wrong in the apps.

### Added

- **Audio packs.** Recordings a learner downloads once and keeps on the device, listed in
  `content/audio/packs.json`, hosted anywhere with HTTPS and CORS, cached in the browser's Cache
  Storage or the app's data folder. Two kinds, labelled everywhere they play: *official* (USCIS's own
  MP3 track per question of the 2008 test — the question and its answers read by a person, public
  domain, 100 tracks, 30.5 MB) and *synthetic* (the "Citiz voice", generated once by the maintainer
  with ElevenLabs from the verified text; no learner ever calls ElevenLabs). The official recording is
  offered after the answer is revealed and in Browse, so no practice mode gives the answer away;
  "Listen" keeps reading the question alone. Without a pack, the device voice is used, silently.
- **The Citiz voice**, ElevenLabs' Sarah, in three packs: the 2025 test's questions and accepted
  answers (533 clips, 9.7 MB), the 2008 test's questions (100 clips, 2.5 MB) and the reading and
  writing words (98 clips, 0.9 MB). A local Whisper model transcribed every clip before a person
  listened; the maintainer approved the three packs by ear on 2026-09-13.
- Settings › Audio: download, progress, cancel, delete, and where packs come from; the "What runs
  where" table gains a recordings row that names the host only once a pack is on the device;
  one-time offers where a pack helps: on Prepare the official recordings of the learner's test, then
  the Citiz voice for it; on Communicate the Citiz voice for the vocabulary. Each pack is offered once,
  one per visit, and wears the same label as its clips. Strings in all seven languages.
- `tools/audio/`: `fetch_uscis_2008.py` builds the official pack from uscis.gov;
  `generate_elevenlabs.py` lists voices, makes samples with a page to compare them by ear, counts
  characters and generates the synthetic packs (resumable; key from `ELEVENLABS_API_KEY` or a
  git-ignored `.env`, which `set-elevenlabs-key.sh` writes only once ElevenLabs recognises the key);
  `check_clips.py` transcribes every generated clip with a local Whisper model, given no hints, and
  lists the ones worth a listen; the README has the macOS setup and the IIS `web.config` for the host.
- The content validator checks packs: every clip points at a real question, answer index or word;
  official packs hold recordings only; answers of dynamic questions are never recorded; sizes add up.
- ADR-0004 (proposed, revised 2026-09-13): spoken answers are transcribed on the device by the
  lightest route that passes the accent, false-acceptance and privacy gates (the platform's own
  recogniser, Whisper.net or Gemma 4 E2B); choosing among accepted answers gets its own ADR.

## [0.4.0] — 2026-09-01

Verified content. Every official fact Citiz shows was compared with its official document on
2026-09-01; `citiz content report` answers "Every entry is approved" and the "Not yet verified" labels
are gone from the interface because the content earned it. The log of what was compared, what was
wrong and the decisions taken is `content/exams/VERIFICATION.md`.

Also in this release: the Spanish interface pack, read end to end by a second fluent speaker, is
now `Reviewed`; `Citiz.Hybrid` runs on the iOS simulator for the first time.

### Fixed

- **2025 bank**: 13 questions differed from USCIS form M-1778 (09/25), because the bank had been
  transcribed from the 2020 test wording. Corrected verbatim: the answers to questions 3, 13, 31, 33,
  41, 60, 68, 93, 115 and 118; the prompt of question 97; the Cabinet-level list of question 48
  ("Secretary of War (Defense)", "Vice-President", and six more positions); the official closing line
  of question 117 kept as its note.
- **2008 bank, question 39** (number of Supreme Court justices) is now a dynamic answer
  (`supreme-court-justices`), as USCIS moved it to its *Check for Test Updates* page.
- **Statue of Liberty** (2008 Q95, 2025 Q120): the answers USCIS marks "also acceptable" — New Jersey,
  near New York City, on the Hudson (River) — are accepted by the matcher, with the official remark
  kept as the note.
- **Dynamic answers** list exactly the forms USCIS accepts; the Chief Justice is recorded as
  "John G. Roberts, Jr." as the Court writes it.
- **Discovery capsules**: the Grand Canyon capsule claimed the canyon's rocks are among the oldest
  exposed on Earth; the National Park Service says otherwise (about two billion years, against four
  billion for the oldest known). Reworded, and every capsule's facts now cite the page that states them.
- The sticky top bar is nearly opaque (96% instead of 92%) and declares the `-webkit-` prefixed
  `backdrop-filter` too, so it reads cleanly even where the blur is not rendered (iOS 15–17 only
  honour the prefixed form; headless WebKit screenshots skip the blur entirely).

### Added

- The 65/20 question list for the 2025 test (20 questions), which enables the 65/20 practice mode for
  applicants who filed on or after October 20, 2025.
- `tools/content-verify/`: downloads the official USCIS documents and compares every prompt, answer,
  heading, asterisk and vocabulary word with `content/`; exit code 1 on any difference.
- `verifiedOn` dates on every source; the official PDFs and speaker.gov added to the monitored
  sources catalog.
- `Citiz.Hybrid` builds and runs on the iOS simulator (iPhone 17, iOS 26.5) and on the Android 16
  emulator from a Mac with the `maui` workload; the README documents the `simctl`, SDK and `adb`
  steps, including why a Debug build must be deployed with the `Install` target.
- Native text-to-speech on Android and iOS (`AndroidSpeechService`, `AppleSpeechService`):
  Android's system WebView has no speech voices, so the native host now reads words and questions
  aloud with the platform engine, on the device, choosing the best installed voice (Apple: Premium >
  Enhanced > Default, never a novelty voice; Android: highest quality local voice, the engine's
  default among equals). Verified on the Android emulator with Google TTS and by ear on the iOS
  simulator, where the rate is mapped to Apple's 0–1 scale (0.5 is normal) so the learner hears the
  intended, slightly slow pace instead of near-maximum speed. Better voices installed by the learner
  are picked up automatically.
- Safe-area insets on Android (`SafeAreaEdges="All"`), so the status bar and gesture bar no longer
  overlap Citiz's own bars on Android 15+.
- Singular strings for a one-day streak and an interview tomorrow, in all seven languages, so Home no
  longer says "1 days".

### Changed

- `content/exams/VERIFICATION.md` is now a dated verification log with the transcription decisions,
  instead of a to-do list.
- READMEs, CONTRIBUTING and the roadmap describe the verified state.
- Spanish pack: weekday abbreviations readable across Latin America (Lu Ma Mi Ju Vi Sá Do instead of
  the Spain-style X for Wednesday), and four manifesto lines reworded ("gratuito", not "libre", for
  free of charge).
- The Spanish interface pack is `Reviewed` (a second fluent speaker read all 254 strings); five
  packs remain machine drafts.
- The "What runs where" table in Settings answers the speech row from the speech service in use
  ("On your device" for a local voice) instead of always saying "Your browser's voice service".

## [0.3.0] — 2026-08-25

The professional foundation. The scaffold from 0.2.0 did not compile; this release replaces every
source file and turns the design into a working, tested product.

### Added

- **Content repository** (`content/`): both official civics banks (2008: 100 questions; 2025: 128
  questions) transcribed verbatim with sources; versioned administration rules including the 65/20
  special consideration; dynamic answers for officeholders kept apart from the banks; the official
  reading and writing vocabulary; twelve discovery capsules; a catalog of monitored official sources;
  JSON Schemas for every file; a written format spec with the three content rules.
- **Review status** on every entry (`draft`, `needs-review`, `approved`, `outdated`), labelled in
  the interface, summarized by `citiz content report`.
- **`Citiz.Core`**: `ExamVersion` with data-driven rules, `ExamPolicy` (version by filing date, pass
  and fail thresholds), `ExamSession` (a sitting that stops the moment the outcome is decided,
  reproducible with a seed), `AnswerMatcher` (deterministic evaluator that understands USCIS's
  parenthesis notation), `QuestionBank`, `DynamicAnswer`, `SourceReference`.
- **`Citiz.Content`**: `IContentStore` (disk and HTTP implementations), source-generated JSON
  loading, `ContentMapper` with contributor-readable errors, `ContentRepository` with per-file
  caching, `ContentValidator` with cross-file checks (contiguous numbering, bank size, overlapping
  versions, dynamic keys, 65/20 numbers, capsule references, feeds).
- **`Citiz.Learning`**: `ProgressLedger` with streak-based spaced review and a versioned, exportable
  snapshot.
- **`Citiz.Discovery`**: date-based daily pick (no profiling), related capsules and questions.
- **`Citiz.Games`**: game catalog with honest status, `MultipleChoiceBuilder` whose distractors are
  real official answers, the *Civics challenge*.
- **`Citiz.Localization`**: `SupportedLanguages` as the single source of truth with a review status
  per pack, browser-language normalization, `LocalizationService` decoupled from HTTP, a pack
  validator (parity, empty values, placeholders).
- **`Citiz.AI`**: `ICitizAiService` with an execution class for disclosure; `NoAiFallbackService`.
- **`Citiz.Web`**: rebuilt as a real app — home with the daily capsule and live progress; Prepare
  with flashcards, multiple choice, typed answers, a practice test and a browsable bank; Communicate
  with the vocabulary lists read aloud and dictation; Discover with capsule pages; Play & Learn;
  Settings with language profile, exam settings, export and delete; About. Accessible layout (skip
  link, live region, focus, 44px targets), dark mode, right-to-left, offline-first service worker,
  PWA icons.
- **`citiz` CLI**: `content validate`, `content report`, `localization validate`,
  `localization status`, `exam resolve`, `exam simulate` (a practice sitting in the terminal).
- **`Citiz.Api`** rewritten over the content repository; **`Citiz.ContentWorker`** now hashes the
  monitored sources and reports changes.
- **Tests**: 127 across Core, Content, Learning, Games and Localization, including "the shipped
  content validates" and "the language packs agree with English".
- **Repository**: central package management with audit-as-error, reproducible builds, XML docs on
  every public member, `.editorconfig` enforced in build and CI, CI/CodeQL/Pages/Dependabot
  workflows, CODEOWNERS, issue templates for bugs, content corrections and translations, bilingual
  README, CONTRIBUTING, SECURITY, PRIVACY, GOVERNANCE, ROADMAP, ADR-0003, EDR-0002, the founding
  design document with corrected numbering, a content verification checklist.

### Changed

- Interface language packs expanded from 39 to ~200 keys; five packs are labelled machine drafts.
- The 65/20 designation moved from a per-question flag to a per-version list, so an unrecorded list
  disables the mode instead of silently degrading it.

### Removed

- Hard-coded exam versions in code, the fake progress numbers in the interface, and the two-question
  sample bank.

## [0.2.0] — 2026-08-25

Multilingual local-first scaffold (generated; did not compile).

## [0.1.0] — 2026-08-24

Initial scaffold.
