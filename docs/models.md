# Models

These are the recognition models that TinyASR publishes at the
[commit this package is built from](https://github.com/dkaraush/tinyasr/tree/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models).
The languages are the ones that each file declares, and the ones that `ITinyAsrEngine.Languages` returns.

| File | Languages | Size |
| --- | --- | --- |
| `am.tzf.gz` | `am` | 35.0 MiB |
| `ar.tzf.gz` | `ar`, `ar-EG`, `ar-Levantine`, `ar-Gulf`, `ar-IQ`, `ar-MA`, `ar-DZ`, `ar-TN`, `ar-LY`, `ar-SD`, `ar-YE`, `ar-MR` | 29.8 MiB |
| `be.tzf.gz` | `be` | 35.1 MiB |
| `bg-sr-hr-bs-sl-mk.tzf.gz` | `bg`, `sr`, `sr_latn`, `hr`, `bs`, `sl`, `mk` | 35.1 MiB |
| `bn.tzf.gz` | `bn` | 34.2 MiB |
| `el.tzf.gz` | `el` | 34.2 MiB |
| `en-es-it-pt.tzf.gz` | `en`, `es`, `it`, `pt` | 30.7 MiB |
| `en-fa.tzf.gz` | `en`, `fa` | 28.7 MiB |
| `en-km.tzf.gz` | `en`, `km` | 28.7 MiB |
| `en-ru-uk.tzf.gz` | `en`, `ru`, `uk` | 31.9 MiB |
| `fa.tzf.gz` | `fa` | 34.2 MiB |
| `fr-de.tzf.gz` | `fr`, `de` | 30.8 MiB |
| `gu-bn-pa-si-or-as.tzf.gz` | `gu`, `bn`, `pa`, `si`, `or`, `as` | 36.5 MiB |
| `he.tzf.gz` | `he` | 36.0 MiB |
| `hi-mr-ur.tzf.gz` | `hi`, `hi-Deva`, `mr`, `mr-Deva`, `ur` | 30.4 MiB |
| `hu-fi-et.tzf.gz` | `hu`, `fi`, `et` | 36.0 MiB |
| `id-ms.tzf.gz` | `id`, `ms` | 29.9 MiB |
| `ja.tzf.gz` | `ja`, `ja-Hira`, `ja-Kana` | 37.0 MiB |
| `ka-hy.tzf.gz` | `ka`, `hy` | 35.1 MiB |
| `kk-ky.tzf.gz` | `kk`, `ky` | 36.0 MiB |
| `ko.tzf.gz` | `ko` | 36.0 MiB |
| `ku.tzf.gz` | `ku-Kurmanji`, `ku-Sorani` | 35.1 MiB |
| `lt-lv.tzf.gz` | `lt`, `lv` | 35.1 MiB |
| `mn.tzf.gz` | `mn` | 35.0 MiB |
| `my.tzf.gz` | `my` | 34.2 MiB |
| `nl-sv-no-da-is-af.tzf.gz` | `nl`, `sv`, `no-Bokmål`, `no-Nynorsk`, `da`, `is`, `af` | 36.5 MiB |
| `pl-cs-sk.tzf.gz` | `pl`, `cs`, `sk` | 30.3 MiB |
| `ro-sq.tzf.gz` | `ro`, `sq` | 35.1 MiB |
| `ta-te-kn-ml.tzf.gz` | `ta`, `te`, `kn`, `ml` | 37.0 MiB |
| `tg.tzf.gz` | `tg` | 35.0 MiB |
| `th-lo.tzf.gz` | `th`, `lo` | 35.1 MiB |
| `tk.tzf.gz` | `tk` | 35.1 MiB |
| `tr-az.tzf.gz` | `tr`, `az` | 29.9 MiB |
| `tt-ba.tzf.gz` | `tt`, `ba` | 36.0 MiB |
| `uz.tzf.gz` | `en`, `uz-Latn`, `uz-Latin-Russian`, `uz-Cyrl` | 32.6 MiB |
| `vi.tzf.gz` | `vi` | 35.1 MiB |
| `yue.tzf.gz` | `yue` | 37.9 MiB |
| `zh.tzf.gz` | `zh-Hans`, `zh-Hant` | 35.5 MiB |

A plain code also works for a language with variants: `uz` takes the first one, `uz-Latn`. Pass the exact code when the
script or the dialect matters.

One engine loads one recognition model. To cover more languages, create one engine per model, and detect the language with
the candidates of all of them.

The other files are:

| File | For | Size |
| --- | --- | --- |
| `silero_vad.onnx.gz` | Finding the speech. Required. | 1.8 MiB |
| `tinylid.bin.gz` | `DetectLanguageAsync` | 3.7 MiB |
| `tinypar.tpar.gz` | Paragraphs in long texts | 0.7 MiB |

The same models are on [Hugging Face](https://huggingface.co/TelegramMessenger/TinyASR), according to the TinyASR README.
