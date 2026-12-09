# Riot Developer Portal — product description draft for the owner

Prepared 2026-12-09 for the owner to submit under the registered product name.
This draft **has not been submitted or approved**. The owner must add the
Portal's required product URL, prototype/screenshots and contact details, and
confirm the intended key class before submission. Do not include API keys,
player identifiers or real match data in the application.

## Product description (English, ready to paste)

**Product name:** Improved Train — Build Intelligence

Improved Train is a League of Legends post-game analysis product. The current
prototype lets a player look up a Riot ID and review completed match summaries,
encounters, and historical relationships. Build Intelligence is a gated backend
feature that has been implemented and tested with synthetic match data; it is
not yet collecting real matches or publicly serving build data. We request
review of a small private pilot before enabling it.

For an eligible completed Summoner's Rift 5v5 match in a public normal or
ranked queue, the proposed pilot would use Riot's Match-V5 match list, match
detail and timeline endpoints to capture the match once by Match ID. The
snapshot would contain all ten participants so that any participant can later
be analyzed without repeatedly fetching the same match. For each participant,
we would retain the Riot-provided PUUID, participant/team IDs, champion,
position, result, KDA, final items, summoner spells, runes and item events.
Relationships such as teammate and opponent would be derived from Team ID; a
lane opponent would be shown only when the positions match unambiguously. Riot
ID names and tags would be treated as mutable display attributes, not stable
identities. We would not infer hidden players' identities, contact players, or
present inferred social relationships as verified facts.

The purpose is to let players inspect their own historical matches and learn
from aggregated post-game build patterns by patch, champion, role and queue.
A future matchup view may compare these patterns by opposing champion, subject
to Riot's review. We would not provide live-game scouting, overlays, active
match recommendations, automated decisions, hidden information, MMR/ELO
estimates, or game-session-specific advantages. Custom match history would be
excluded from public Build Intelligence use unless Riot authorizes a specific
opt-in flow.

We propose a private, on-demand pilot capped at 100 new unique matches per UTC
day, without backfill or public Build Intelligence API access. The proposed
retention is 30 days for match detail, participant observations and item
timeline, pending Riot's guidance. We would implement verified deletion in
response to applicable player requests or Riot Channels notices before the
pilot, and remove Riot game information if API rights terminate. We seek
confirmation that storing the ten participants and timeline for this period is
acceptable and would adjust or minimize fields as Riot directs.

The Riot API key would be held only as a server-side runtime secret. Calls to
Riot would use HTTPS; application, method and service limits, Retry-After,
bounded concurrency and retries would be respected. Match data would be stored
in an access-controlled, encrypted Development database with a configured
retention policy. The pilot would run privately under the owner's supervision.
No Riot API key or raw match response would be sent to a browser, placed in
source control or ordinary logs. The existing prototype does include PUUID in
some player API responses and routes; we will review and minimize this before
any public release. Build Intelligence's public API and real ingestion
switches are currently disabled.

The product may eventually offer a free tier supported by advertising on the
product's own pages, never in Riot-owned surfaces. Advertising and any public
release would remain disabled until the product's registration/status and the
appropriate API key permit them. We will display Riot's required legal
attribution in a readily visible location before any player-facing pilot, use
approved assets, and keep the product description current when features change.

The prototype currently uses Account-V1 for Riot ID resolution and Match-V5
for completed match history. League-V4 may be used for the existing ranked
profile display. Static game assets are sourced from Data Dragon. No League
Client, Live Client, Replay API or RSO integration is used by Build
Intelligence. We request guidance on the key type and exact conditions for the
private pilot, then on a separate Production key review before any public
release.

## Questions to send with the application (English)

1. May a registered private product fetch a completed non-custom 5v5 Match-V5
   match and timeline once, then store the Riot-provided PUUID and build/event
   data for **all ten participants** when only one participant initiated the
   request? Does the answer differ for a future public product?
2. Is 30-day retention acceptable for match detail, participant observations
   and item timeline? Which fields must be minimized or removed, and what
   deletion or retention requirements apply to derived aggregate statistics?
3. What is the required handling of Riot Channels deletion notices or a
   player's direct request when that player appears in matches initiated by
   someone else? Should the whole match, only their observation, or all
   identifying relationships and derived results be removed?
4. May we show identifiable historical teammate/opponent and unambiguous lane
   opponent relationships from completed matches? Are there additional limits
   for hidden players or for relationships inferred from multiple matches?
5. May we publish historical build summaries and aggregate win rates by
   champion, patch, role, queue and opposing champion? Are there minimum
   sample sizes, delay periods or presentation restrictions that Riot expects
   to preserve decision diversity and avoid live-game advantages?
6. For a supervised private pilot capped at 100 newly stored matches per day,
   which registration status and key class should be used? At what point must
   we request a Production key for beta or public access?
7. Are ads on our own free product pages acceptable once the product is
   `Approved` or `Acknowledged`, with no ads on Riot-owned properties? Does
   Riot need to review the placement or any additional monetization details?

## Actions reserved for the owner

- Confirm the registered product name and add a working prototype/mockup link
  that demonstrates the user flow; Riot's [League guidance](https://developer.riotgames.com/docs/lol#game-policy)
  asks for a viewable flow when considering Production access.
- Submit or update the product in [Riot Developer Portal](https://developer.riotgames.com/docs/portal#product-registration),
  include the complete feature description and questions, and retain the
  resulting status and written answers in the private project record.
- Decide whether the initial pilot is owner-only or serves a small private
  community; request the key type Riot specifies. Public beta needs a
  Production key under the [Portal rules](https://developer.riotgames.com/docs/portal#api-keys).
- Approve the final retention/deletion policy and separately authorize any
  real-data pilot after the technical guards in the
  [F5B matrix](BUILD_INTELLIGENCE_F5A_COMPLIANCE.md) pass.
