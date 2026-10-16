# Vietnamese translation: Antigravity Flash versus current Sol

Measured and manually reviewed 2026-10-13 (Asia/Saigon). Ten matched synthetic texts: eight sentence/fragment cases and two complete paragraphs. Current Lexnip translation uses GPT-6.1-Sol / low, not the Luna model used for definitions. Antigravity uses Gemini 3.8 Flash Low / low in a persistent official account-authenticated CLI session.

## Judgment

Flash was useful for understanding the source and substantially faster to finish in this run. I give Sol a modest quality edge for tone, precise word choice, and literary form in this small sample, rather than a broad accuracy win. Flash was not uniformly worse: it handled the idiom naturally and translated the logical constructions correctly. No provider reversed the tested negation, misread the counterfactual, selected the punitive sense of sanction, or dropped a sentence from either paragraph.

If choosing for nuanced game prose today, this sample supports retaining Sol for clicked translation while considering Flash for faster definitions. Flash is also a plausible translation alternative when speed matters more than preserving every tonal distinction. This is an assessment only; no provider or app behavior was changed.

## Latency

The first request is excluded from the matched warm statistics below. Sol reuses its HTTP connection; Flash reuses its running CLI process. Latencies include normal credential/request work and exclude UI rendering. The app currently presents sentence translation only after the completed result, so completion is the user-relevant measurement; earlier token timing is diagnostic.

| Metric, nine matched warm requests | Current GPT-6.1-Sol / low | Antigravity Flash Low / low |
| --- | ---: | ---: |
| Median first response text | 3.17 s | 2.26 s |
| Median complete translation | 4.30 s | 2.44 s |
| Completion range | 3.42 s–8.23 s | 1.91 s–8.33 s |
| First request, including CLI startup on Flash | 4.46 s | 6.45 s |

Flash's median completion latency was 43.2% lower. It still had an 8.33 s outlier, so the median is not a guarantee. The production 3-second first-meaning target is a definition target; this review does not assume an equivalent translation acceptance threshold.

## Quality distinctions

| Source feature | Current Sol | Flash | Assessment |
| --- | --- | --- | --- |
| wry smile after another delay | nụ cười chua chát | nụ cười gượng gạo | Sol better suggests rueful irony; Flash sounds forced/awkward |
| a new tax remains in force | Sắc thuế mới | Mức thuế mới | Sol retains the tax itself; Flash shifts toward the rate |
| took credit for his work | nhận công về mình cho việc anh làm | nhận vơ công sức của anh về mình | Flash is more idiomatic and conveys undeserved credit clearly |
| harbour holding its breath | bến cảng đang nín thở | bến cảng, như đang nín thở | Sol keeps direct personification; Flash softens it |
| not all; past counterfactual; sanction approval | Meaning preserved | Meaning preserved | No clear accuracy difference on these checks |

The wry-smile judgment is an editorial inference from the English sense and Vietnamese renderings. [Cambridge](https://dictionary.cambridge.org/dictionary/english/wry) and [Collins](https://www.collinsdictionary.com/dictionary/english/wry) describe wry as amusement at a bad or difficult situation, supporting the need to retain an ironic/rueful element. Neither Vietnamese phrase is a universal replacement for wry in every context. The other comparisons are direct bilingual judgments against the supplied source, not dictionary-scored grades.

## Complete source and outputs

### 1. Plain sentence

**English:** The weary detective sat down on the steps after another sleepless night.

**Sol (4.46 s):** Viên thám tử mệt mỏi ngồi xuống bậc thềm sau thêm một đêm mất ngủ.

**Flash (6.45 s):** Viên thám tử mệt mỏi ngồi bệt xuống những bậc thang sau một đêm nữa mất ngủ.

**Review:** Both preserve the main meaning. Flash adds ngồi bệt, implying a heavier/plopping action not explicit in sat down; Sol is slightly more restrained. Both choose a plausible Vietnamese rendering of steps without visual context.

### 2. Wry smile / tone

**English:** He gave a wry smile when the committee announced yet another delay.

**Sol (6.26 s):** Anh ấy nở một nụ cười chua chát khi ủy ban thông báo lại trì hoãn thêm một lần nữa.

**Flash (1.98 s):** Anh ấy nở một nụ cười gượng gạo khi ủy ban thông báo về một lần trì hoãn nữa.

**Review:** Sol's chua chát is closer to rueful irony here, though it can sound more bitter than the original. Flash's gượng gạo primarily suggests a forced/awkward smile and loses the humorous aspect. This is a nuance preference, not an exact one-to-one lexical equivalence.

### 3. Weak evidence / precision

**English:** The evidence established only a tenuous connection between the two events.

**Sol (3.92 s):** Bằng chứng chỉ cho thấy một mối liên hệ mong manh giữa hai sự kiện.

**Flash (8.33 s):** Bằng chứng chỉ cho thấy một mối liên hệ mong manh giữa hai sự kiện.

**Review:** Identical Vietnamese text; both preserve the weak evidence and limited connection.

### 4. Resignation / paragraph

**English:** By the time the final announcement came, she seemed resigned to another delay. She folded the newspaper, put it back in her bag, and found a quieter seat near the end of the platform. Around her, other passengers argued with the station staff or searched for alternative routes on their phones. She had missed the first connection already and knew there was little chance of arriving before dinner. When an employee offered an apology, she nodded without looking up from her book.

**Sol (8.23 s):** Khi thông báo cuối cùng được đưa ra, cô dường như đã cam chịu việc chuyến tàu lại bị hoãn. Cô gấp tờ báo, cất lại vào túi rồi tìm một chỗ ngồi yên tĩnh hơn gần cuối sân ga. Xung quanh cô, những hành khách khác tranh cãi với nhân viên nhà ga hoặc tìm các tuyến đường thay thế trên điện thoại. Cô đã lỡ chuyến nối tiếp đầu tiên và biết rằng khó có thể đến nơi trước bữa tối. Khi một nhân viên lên tiếng xin lỗi, cô chỉ gật đầu mà không ngẩng lên khỏi cuốn sách đang đọc.

**Flash (2.92 s):** Đến khi có thông báo cuối cùng, cô dường như đã cam chịu thêm một lần hoãn chuyến nữa. Cô gấp tờ báo lại, cất vào túi rồi tìm một chỗ ngồi yên tĩnh hơn ở gần cuối sân ga. Xung quanh cô, những hành khách khác tranh cãi với nhân viên nhà ga hoặc tìm kiếm lộ trình thay thế trên điện thoại. Cô đã lỡ chuyến chuyển tiếp đầu tiên và biết rằng khó có khả năng đến nơi trước bữa tối. Khi một nhân viên nói lời xin lỗi, cô chỉ gật đầu mà không ngẩng lên khỏi cuốn sách của mình.

**Review:** Both translate all five sentences and retain the resignation, missed connection, low chance of arrival, and nonverbal response to the apology. Their travel-connection phrasing is understandable but could be smoother; neither omits a sentence or invents an extra event.

### 5. Reluctant agreement / paragraph

**English:** After an hour of argument, the council reluctantly acquiesced to the governor's demand. The new tax would remain in force until the end of winter, even though several members warned that the villages could scarcely afford it. The governor promised to review the situation in spring but refused to put that promise in writing. As the meeting ended, the councillors gathered their papers in silence. Outside the chamber, a small crowd waited to hear whether their petition had changed anything.

**Sol (6.84 s):** Sau một giờ tranh luận, hội đồng miễn cưỡng chấp thuận yêu cầu của thống đốc. Sắc thuế mới sẽ tiếp tục có hiệu lực cho đến hết mùa đông, mặc dù một số thành viên cảnh báo rằng các làng khó lòng kham nổi. Thống đốc hứa sẽ xem xét lại tình hình vào mùa xuân nhưng từ chối ghi lời hứa ấy thành văn bản. Khi cuộc họp kết thúc, các thành viên hội đồng lặng lẽ thu dọn giấy tờ. Bên ngoài phòng họp, một đám đông nhỏ đang chờ nghe xem bản kiến nghị của họ có làm thay đổi được điều gì hay không.

**Flash (2.70 s):** Sau một giờ tranh luận, hội đồng miễn cưỡng chấp thuận yêu cầu của thống đốc. Mức thuế mới sẽ tiếp tục có hiệu lực cho đến hết mùa đông, dù một vài thành viên đã cảnh báo rằng các ngôi làng khó lòng gánh vác nổi. Thống đốc hứa sẽ xem xét lại tình hình vào mùa xuân nhưng từ chối đưa lời hứa đó thành văn bản. Khi cuộc họp kết thúc, các thành viên hội đồng thu dọn giấy tờ trong im lặng. Bên ngoài phòng họp, một đám đông nhỏ đang chờ đợi để xem liệu kiến nghị của họ có thay đổi được điều gì hay không.

**Review:** Both retain reluctant agreement, the winter deadline, limited ability to afford the tax, refusal to put the promise in writing, and the petition. Sol's sắc thuế mới preserves a newly introduced tax more precisely than Flash's mức thuế mới, which suggests a new rate. Sol's kham nổi is also smoother for affordability.

### 6. Idiom / interpersonal tone

**English:** He gave her the cold shoulder after she took credit for his work, but she pretended not to notice.

**Sol (3.81 s):** Anh tỏ ra lạnh nhạt với cô sau khi cô nhận công về mình cho việc anh làm, nhưng cô giả vờ không nhận ra.

**Flash (2.44 s):** Anh ấy tỏ ra lạnh nhạt với cô sau khi cô nhận vơ công sức của anh về mình, nhưng cô vẫn vờ như không nhận thấy.

**Review:** Both interpret cold shoulder non-literally as lạnh nhạt. Flash's nhận vơ công sức is more natural and captures taking undeserved credit more clearly than Sol's nhận công về mình cho việc anh làm. Slight Flash preference for this sentence.

### 7. Negation and quantifier

**English:** Not all the witnesses denied seeing him leave; two admitted that they had watched him walk out.

**Sol (4.30 s):** Không phải tất cả các nhân chứng đều phủ nhận việc nhìn thấy anh ta rời đi; hai người thừa nhận rằng họ đã chứng kiến anh ta bước ra ngoài.

**Flash (2.57 s):** Không phải tất cả nhân chứng đều phủ nhận việc nhìn thấy anh ta rời đi; hai người đã thừa nhận rằng họ có nhìn thấy anh ta bước ra ngoài.

**Review:** Both preserve not all, rather than changing it to none/all, and keep the two witnesses who admitted seeing him. No reversal of scope or polarity.

### 8. Past counterfactual

**English:** Had he known the contract could not be cancelled, he would never have signed it.

**Sol (3.42 s):** Nếu biết hợp đồng không thể hủy bỏ, anh ấy đã không bao giờ ký nó.

**Flash (2.31 s):** Nếu biết rằng hợp đồng không thể bị hủy bỏ, anh ấy đã không bao giờ ký nó.

**Review:** Both preserve the hypothetical past condition and the never-sign consequence; Vietnamese does not need English tense morphology to communicate this conditional. Sol is slightly less wordy, with no meaningful accuracy advantage.

### 9. Sanction / approve, not punish

**English:** The council refused to sanction the expedition until the missing maps were recovered.

**Nearby context, not additional translation source:** The council refused to sanction the expedition until the missing maps were recovered. Without its approval, the treasury would release neither ships nor supplies.

**Sol (5.71 s):** Hội đồng từ chối phê chuẩn cuộc thám hiểm cho đến khi những tấm bản đồ bị thất lạc được tìm lại.

**Flash (1.91 s):** Hội đồng từ chối phê chuẩn chuyến thám hiểm cho đến khi tìm lại được những tấm bản đồ bị thất lạc.

**Review:** Both correctly use phê chuẩn, not a punitive sense of sanction. Nearby context is used for disambiguation rather than translated as extra source text.

### 10. Literary fragments and personification

**English:** Not a soul in sight. Just the harbour, holding its breath.

**Sol (4.01 s):** Không một bóng người. Chỉ có bến cảng đang nín thở.

**Flash (1.98 s):** Không một bóng người. Chỉ có bến cảng, như đang nín thở.

**Review:** Both preserve the short fragments and deserted atmosphere. Sol retains direct personification: bến cảng đang nín thở. Flash adds như, softening it into a comparison. Slight Sol preference for fidelity to literary form; both are natural.

## Method and evidence

- The exact production translation instructions were extracted from ChatGptConnection.cs for Flash. Both providers received the identical Source and NearbyContext fields. Flash additionally receives a harness instruction to avoid tools and previous requests. Sol calls the actual production TranslateAsync using Lexnip's existing grant.
- Flash finished its ten requests before Sol began. Requests within each provider were sequential. The first request from each provider is shown separately; the remaining nine are paired in warm comparisons. Model selections were explicit, and no API-key route was configured.
- Flash CLI version 1.3.3. No tool execution occurred in the observed translation stream. CLI history persists across turns; Sol requests are stateless. The review did not test long-lived session contamination, malformed OCR, model refusals, or adversarial source instructions.
- All twenty responses were nonempty Vietnamese translations without explanation headers or additional source paragraphs. That is an output check, not proof of perfect semantic accuracy.
- Human editorial judgments here are not blind: the provider identities were visible. The sample is small and hand-selected. No automatic quality scores or universal model ranking are claimed. It does not justify paying for or choosing a model beyond the configurations actually tested.
- Reproducible harnesses and raw synthetic inputs/results are retained in the Git-ignored .artifacts/antigravity-latency directory: translation.mjs, translation-fixtures.json, flash-translation-results.json, chatgpt-translation-results.json, and the extended chatgpt/Benchmark.csproj. No account identities or credentials are exported.

Reproduction, from the repo (uses account allowances):

```powershell
node .artifacts/antigravity-latency/translation.mjs
$dotnetExe = & ./scripts/dotnet.ps1
& $dotnetExe run --project .artifacts/antigravity-latency/chatgpt/Benchmark.csproj -c Release -- C:/Repos/lexnip/.artifacts/antigravity-latency translation-fixtures.json chatgpt-translation-results.json translation
node .artifacts/antigravity-latency/translation-report.mjs
```

Related evidence: [definition quality](antigravity-definition-quality.md). The earlier CLI definition latency comparison remains in Git history. These translation requests are separate from both earlier definition samples.
