# ECHO-CHAMPION-INTELLIGENCE-02 — PR 4

Base: PR #169 (`f706eeb273cd686bbe9550fc570435521c5bc5dd`). PR4 remains a stacked Draft; this report describes implementation and test evidence.

## Data audit (read-only snapshot, 2026-12-20)

Run `scripts/champion-insights/audit-relations.sql` with a read-only PostgreSQL role. It groups only aggregate champion/role statistics and emits no player identities.

- Corpus: 1,398 complete, non-synthetic, non-expired matches; 13,970 role-known participants.
- Direct-lane pointer coverage: 13,936 non-null references, all 13,936 resolved reciprocally to a same-match participant on the other team with the same unique role.
- Reference champions in the wider corpus: Yunara ADC 96/96 direct; Lux Support 199/200; Veigar Mid 162/162; Garen Top 101/101; Lee Sin Jungle 105/106.
- Unique direct opponent pairs and sample thresholds:

| Champion/role  | Pairs | >=3 | >=5 | >=10 | >=20 | >=30 | Median | Max |
| -------------- | ----: | --: | --: | ---: | ---: | ---: | -----: | --: |
| Yunara ADC     |    26 |  14 |   7 |    1 |    0 |    0 |      3 |  12 |
| Lux Support    |    49 |  24 |  17 |    4 |    0 |    0 |      2 |  19 |
| Veigar Mid     |    51 |  21 |  12 |    3 |    0 |    0 |      2 |  11 |
| Garen Top      |    43 |  15 |   4 |    1 |    0 |    0 |      2 |  11 |
| Lee Sin Jungle |    44 |  12 |   6 |    1 |    0 |    0 |      2 |  11 |

- Ally-pair aggregates by the four other roles: Veigar 31/43/53/49 pairs; Lux 29/56/64/57; Garen 28/35/45/44; Lee Sin 27/46/47/41; Yunara 39/44/37/34. Per-pair >=3/5/10/20/30 counts and median/max are returned by the audit SQL for each reference role.
- API check against the live `16.24 / 420 / la1` context: Yunara 41 observations / 41 direct / 17 rival pairs / 95 ally pairs; Lux 93/93/29/152; Veigar 87/87/37/141; Garen 63/63/35/129; Lee Sin 49/49/31/110. There were no statistically supported matchup or synergy entries at the configured thresholds. Empty categories are intentional.

The corpus is changing while the 30-second crawler runs; counts are snapshots, not fixed constants.

## Query and contracts

- Final parametrized query: [`PostgreSqlChampionRelationsDataSource.Sql`](../../apps/api/src/LolAnalyzer.Infrastructure/Champions/PostgreSqlChampionRelationsDataSource.cs). It reuses `ChampionObservationSql.ContextPrefix`, materializes the filtered match context once, normalizes roles, requires unique role slots, reciprocal direct-lane references for rivals, and same-team participants for allies. No timeline reads or per-pair queries.
- Endpoint: `GET /api/v1/champions/{championId}/relations?role=&patch=&queueId=&region=`. Contract includes explicit `availability: available | insufficient`, plus DTOs `ChampionRelationsReport`, `ChampionRelation`, `RelationEvidence`, `SynergyRole`, and `RelationsCoverage` in [`ChampionRelations.cs`](../../apps/api/src/LolAnalyzer.Application/Champions/ChampionRelations.cs).
- Cache is independent and bounded by the existing per-report single-flight cache. Frontend fetch is delayed until the section approaches view; failure does not block runes, skill order or equipment.
- No schema migration, Riot call or identity field.

## Statistical method

- Base Jeffreys win rate: `(wins + 0.5) / (games + 1)`.
- Matchup reference: selected champion's context-filtered baseline with the analyzed rival pair removed when available. Synergy expectation: mean of the selected champion's leave-pair-out Jeffreys baseline and the ally's leave-pair-out baseline within that ally role.
- Regularized pair rate: `(pairWins + k * expectedRate) / (pairGames + k)`, where `k=12`. Regularized difference is pair posterior mean minus expected rate. UI displays observed win rate and observed difference; the accessible tooltip also includes the reference, expected rate, uncertainty and method.
- Initial thresholds are configurable: at least 10 pair observations, at least 10 reference observations, and a relevant difference of 3 percentage points. Favorable/unfavorable requires the regularized difference beyond that margin and the Wilson-derived uncertainty envelope on the corresponding side. Similar performance requires the envelope inside +/-3 pp. Any other case is insufficient. The conservative difference envelope is an approximation based on Wilson distances, not an exact simultaneous 95% interval; raw-pair Wilson 95% bounds are exact for the displayed binomial calculation.
- Additional games shown are the count needed to reach the minimum of ten. Sorting is deterministic: regularized association, support, then champion ID. No causal claim.
- No recommendations are filled from weak samples. This snapshot produces zero supported categories for all five checked champions.

## Riot policy

Suggested bans are intentionally omitted. Riot's [League of Legends Developer API Policy](https://developer.riotgames.com/docs/lol) lists apps that dictate player decisions as unapproved and says products should preserve decision diversity and provide multiple choices. The feature therefore presents several historical descriptive associations when evidence supports them; it does not direct a single in-game decision. Riot also requires registered products and auditing of feature changes in its [General Policies](https://developer.riotgames.com/policies/general).

## Performance snapshot

Thirty interleaved calls per data source against the same read-only PostgreSQL context `Lux / Utility / 16.24 / 420 / la1`, with a warmed database buffer cache. The measurements time the Npgsql query plus JSON deserialization (not API cache):

| Data source                |    Median |       P95 | Serialized source bytes |
| -------------------------- | --------: | --------: | ----------------------: |
| Existing Champion Insights | 514.14 ms | 608.83 ms |               1,044,795 |
| New champion relations     | 103.27 ms | 147.83 ms |                  20,086 |

HTTP, 30 interleaved cache-miss contexts then 30 repeats of the same cache key, measured from the worker host against preview API 18093:

| Endpoint  | Cold median / P95 | Hot median / P95 | Example response bytes |
| --------- | ----------------: | ---------------: | ---------------------: |
| insights  | 40.94 / 227.79 ms |   1.72 / 3.00 ms |                  3,020 |
| relations |  29.43 / 62.09 ms |   1.65 / 2.94 ms |                    621 |

P95 cache-hit remains below 10 ms, so the historical 9.97 ms hot P95 regression did not recur. Main Champion Insights content painted in median 440.27 / P95 661.44 ms over 30 Chromium navigations; after scrolling to the deferred section, matchup/synergy data appeared in median 86.70 / P95 275.93 ms. These UI timings were measured with warm API cache. The measured full insights query is slower than the old 199.11/227.63 ms SQL baseline; corpus size, full report payload and environment differ from that historical measurement. The new relations query is separate and did not add latency to the existing SQL path.

`EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)` ran for both final parameterized queries on the same readonly context. Most recent plans: insights 501.17 ms execution, root 15,675 shared-hit and 0 shared-read blocks; relations 65.94 ms, root 3,781 shared-hit and 0 shared-read blocks. Root actual result rows are 1 because each query returns one JSON aggregate. The sum of actual rows across plan nodes was 46,860 and 53,464, respectively (nodes include intermediate CTE rows). Earlier runs showed shared reads while warming the cache; these explain values are single plan snapshots, not medians.

Preview memory snapshot after the 120-view browser matrix: API container 78.97 MiB RSS; Next process about 313 MiB RSS. Browser/asset cache activity makes this a process snapshot, not incremental memory attributable to the section. The source JSON sizes above give the approximate serialization payload; HTTP endpoint response samples were 3,020 and 621 bytes.

## Validation and preview

- Unit: `ChampionRelationsTests` covers regularization, classifications, small/zero/all-win samples, role lists and deterministic ordering.
- PostgreSQL integration: `PostgreSqlChampionRelationsTests` passed in isolated `champion_test`, read-only transaction; checks reciprocity, team/role ambiguity, one-way links and context/synthetic/expiry filters. Focused result 1/1.
- Full .NET unit result: 291 passed, 2 intentionally skipped. Integration suite without opt-in PostgreSQL tests: 143 passed, 18 skipped. Database-enabled full run: 153 passed, 7 skipped and one transient `PostgreSqlDailyQuotaTests` failure; that class rerun passed 2/2. The new relations integration passed 1/1 with the isolated PostgreSQL connection.
- Frontend: 192 tests passed on final rerun; lint/type-check/build passed. Prettier check passed for all changed frontend files; repository-wide `format:check` reports pre-existing formatting in untouched files.
- Chromium: 120 combinations across 8 requested viewports, five reference champions and ES/EN/PT-BR; no page horizontal overflow. Screenshot states with matchup/synergy examples are synthetic fixtures, labelled in filenames; production preview data remains real and currently has insufficient supported combinations.
- GitHub CI for the published PR passed SQL fixtures, .NET restore/build/tests/format, frontend lint/tests/type-check/build/audit, Compose amd64, and API/web ARM64 images.
- Preview is private on `127.0.0.1:18092`; API is `127.0.0.1:18093` on a dedicated network plus the existing PostgreSQL private network, with `ReadOnly=true`, migrations/capture disabled. Existing 18085/18087/18089/18091 and shared 8080–8083 remain untouched.
