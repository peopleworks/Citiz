# Reverse evaluation, December 2026

An idea bank is usually used to go from an idea to a product. A reverse evaluation goes the other way:
take a product that already exists, read all of it, and ask what it is missing. This page says what
came out for Citiz, how it was done, and what was learned, so that the next one is cheaper.

The order of work, the riskiest assumption and what was left out are in
[issue #36](https://github.com/peopleworks/Citiz/issues/36). This page does not repeat them.

## What came out

| | Finding | How it was confirmed | Where it went |
| --- | --- | --- | --- |
| 1 | `main` does not build or publish: a package with a known vulnerability, and audit warnings are errors | CodeQL runs on `main`: green on December 7, red on December 14 and 21 | [#23](https://github.com/peopleworks/Citiz/pull/23) |
| 2 | The Speaker's name would still be shown as *Verified*, and graded against, after January 3, 2027 | Reading the content and the code; the notices, in Chrome | [#24](https://github.com/peopleworks/Citiz/pull/24), [#28](https://github.com/peopleworks/Citiz/issues/28) |
| 3 | Unreadable or newer progress was replaced by the next answer; two tabs overwrote each other; a refused write was silent | In Chrome, with the real interface | [#25](https://github.com/peopleworks/Citiz/pull/25) |
| 4 | *Download my progress* could not be loaded back | There was no such button | [#25](https://github.com/peopleworks/Citiz/pull/25) |
| 5 | The streak forgot days, and the passport counted words as questions | In Chrome, and with the engine | [#26](https://github.com/peopleworks/Citiz/pull/26) |
| 6 | A 503 or a stalled connection hid the copy already on the device | With a real service worker in Chrome | [#27](https://github.com/peopleworks/Citiz/pull/27) |
| 7 | The content worker cannot notice a change between two runs | Reading the code | [#29](https://github.com/peopleworks/Citiz/issues/29) |
| 8 | Three answers in ten seconds are "mastered" | With the engine | [#30](https://github.com/peopleworks/Citiz/issues/30) |
| 9 | Up to 70 of 128 questions are not seen in the week before the interview | Simulation with the shipped intervals | [#31](https://github.com/peopleworks/Citiz/issues/31) |
| 10 | No place for the learner's own senator, representative, governor or capital | Reading the code | [#32](https://github.com/peopleworks/Citiz/issues/32) |

Three more are about what comes next: [#33](https://github.com/peopleworks/Citiz/issues/33) (native
apps), [#34](https://github.com/peopleworks/Citiz/issues/34) (translations) and
[#35](https://github.com/peopleworks/Citiz/issues/35) (sentences).

What was **not** found matters too: no request that the privacy policy does not mention, and no wrong
answer accepted among the cases tried against the checker. The question banks were not compared with
USCIS again; that was done in September and October (`content/exams/VERIFICATION.md`).

## How it was done

1. **Read everything first**: code, content, decision records, roadmap and changelog. The list of what
   is already done or already planned avoids proposing it again.
2. **Reproduce before claiming.** Each failure was seen happening, in the interface or in the engine,
   before it was written down. What did not hold up is not here: the recordings, for example, never say
   an officeholder's name.
3. **Try the obvious fix too.** For the interview date, "never wait longer than a quarter of the time
   left" sounded right and asked for more than 120 questions a day in the last week.
4. **Search outside only for what changes a decision**: the date a Congress begins, what Safari deletes,
   what is known about spacing, how GitHub treats scheduled workflows.
5. **One problem, one pull request**, with its tests, and then all of them merged together and tested
   again.

A way to look at the shared interface without building WebAssembly: a small Blazor Server project that
references `Citiz.SharedUI` and serves `content/` and `i18n/`. It takes seconds to start and runs the
same pages, so a browser test can break things on purpose.

## What was learned

- **A rule that stops the build also stops the corrections.** Failing on a vulnerable package is right.
  Then somebody has to find out the same day, because from that moment nothing can be published.
- **A fact with a known end date should carry it.** Nobody has to remember January 3 if the content does.
- **"There is nothing" and "I could not read it" are different answers.** Treating the second as the
  first is what deleted progress.
- **With no server, the browser is the only copy.** Whoever chooses that also chooses to handle a full
  store, a second tab, an old version still open, and a browser that cleans up.
- **A number that praises needs a test**, like one that scolds. The streak was wrong against the learner
  and the passport in their favour, and nobody had noticed either.

## Not checked

- The Android, iOS and Windows apps were not built or run.
- Safari's notice was tried with its user agent, not on a real iPhone or Mac.
- The live site, and uscis.gov directly: they could not be opened from the machine used.
- The new texts in Chinese, Filipino, Vietnamese and Arabic are machine drafts, like the rest of those packs.
