# Changelog

All notable changes to the API are listed here. The format follows Keep a Changelog and versions follow semantic versioning.

## [1.7.0] - 2026-12-21

### Added

- Shares: `GET /s/{id}` is the web page behind a share link. It shows the achievement name, date and image without the app, with Open Graph tags for link previews
- Shares: `pageUrl` in `ShareResponse` is the absolute link to that page

## [1.6.0] - 2026-12-02

### Added

- Auth: `POST /auth/google` signs in with a Google ID token and creates the account on the first sign-in
- Auth: a Google sign-in links a password account with the same email, and its password stops working

## [1.5.0] - 2026-12-02

### Added

- Routes: `POST /routes/walking` returns a walking route through 2-30 points. The server asks OSRM, so the phone no longer sends its position to the routing provider

## [1.4.0] - 2026-12-02

### Added

- Places: `GET /places/popular` returns the best known sights within 2 km from Wikidata and OpenStreetMap. It answers `202` with a `Retry-After` header while the first search in an area runs, and `503` when Wikidata does not answer
- Feedback: recommendation types `closest_place` and `popular_place`, and an optional `rating` on `POST /feedback`
- `GET /feedback/stats` returns `opened`, `confirmed`, `rejected`, `confirmationRate` and `averageRating`

## [1.3.0] - 2026-11-29

### Added

- Feedback: optional `novelty` object on `POST /feedback` with a `low`, `medium` or `high` level for each of four novelty measures: `distance`, `area`, `recency` and `category`
- `GET /feedback/stats` returns a `novelty` list with counts and rates for every measure and level

## [1.2.0] - 2026-11-28

### Added

- Account: `DELETE /account` deletes the caller's account and every share it published
- `Age` header on cached place searches

### Changed

- `GET /places/near` and `GET /places/in-bbox` are cached for 10 minutes, and the cache is dropped when an area finishes loading
- Publishing a share with a token of a deleted account answers `401` instead of failing on the database

## [1.1.0] - 2026-11-24

### Added

- Areas: `GET /areas/{cell}` and `PUT /areas/{cell}`. An area outside the preloaded regions is filled with named places from OpenStreetMap in the background, so the catalogue works beyond Vilnius
- `429 Too Many Requests` with a `Retry-After` header when area loading limits are reached

## [1.0.0] - 2026-11-22

### Added

- Places: `GET /places/near`, `GET /places/in-bbox`, `POST /places/by-cells` over the Overture Places catalogue for Vilnius
- Accounts: `POST /auth/register`, `POST /auth/login` with JWT bearer tokens valid for 30 days
- Feedback: `POST /feedback`, idempotent by `eventId`, and `GET /feedback/stats` per recommendation type
- Shares: create, read, image and delete for public achievement links
- Problem Details error format with `traceId` on every error
- Request and response examples for every operation
- OpenAPI document served as YAML and JSON under `/openapi/v1`
