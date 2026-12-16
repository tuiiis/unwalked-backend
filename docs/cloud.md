# Cloud architecture

The API runs as one Docker container on Heroku in the EU. Its database is managed PostgreSQL with PostGIS on Neon in Frankfurt. GitHub holds the code, runs every check and publishes the image. How to set everything up from scratch is in [Deployment](deployment.md).

```mermaid
flowchart LR
    phone["Android app"]
    subgraph github["GitHub"]
        repo["unwalked-backend repository"]
        ci["Actions: CI workflow<br/>tests, audit, lint, contract tests, image"]
        uptime["Actions: Uptime workflow<br/>one to four times a day"]
        ghcr["Container Registry<br/>ghcr.io/tuiiis/unwalked-backend"]
    end
    subgraph heroku["Heroku, EU region"]
        router["Router<br/>TLS, HTTPS only"]
        dyno["web dyno, Basic<br/>container from heroku.yml"]
        vars["Config vars<br/>connection string, signing key"]
    end
    subgraph neon["Neon, AWS eu-central-1"]
        pg["PostgreSQL 17 + PostGIS 3.5<br/>database unwalked"]
    end
    osm["OpenStreetMap Overpass"]
    osrm["OSRM, routing.openstreetmap.de"]
    wikidata["Wikidata Query Service"]

    phone -- HTTPS --> router --> dyno
    vars -.-> dyno
    dyno -- "TLS, login unwalked_api" --> pg
    dyno -- "area loading, popular places" --> osm
    dyno -- "popular places" --> wikidata
    dyno -- "walking routes" --> osrm
    repo --> ci
    ci -- "all checks passed" --> heroku
    ci -- "push on main" --> ghcr
    uptime -- "/health, catalogue query" --> router
```

## Where the Cloud criterion is implemented

| Requirement | Where | How to check |
|---|---|---|
| Public URL | Heroku app `unwalked-api` | Open `/health` and `/swagger` on https://unwalked-api-7820623db8c8.herokuapp.com |
| Reproducible deployment | [Deployment](deployment.md) | Follow the steps from an empty Heroku and Neon account |
| Cloud architecture and resource list | Diagram above, [Resources](#resources) | Compare with the [screenshots](#screenshots) |
| Managed service | Neon PostgreSQL with PostGIS | Neon screenshot, `/health` queries the database |
| Secrets outside the code | Heroku config vars, [Configuration](#configuration) | Search the repository and its history for keys, only `.env.example` is committed |
| Network settings | [Network and security](#network-and-security) | `curl -I http://unwalked-api-7820623db8c8.herokuapp.com/health` answers `307` to HTTPS |
| Git history | Public repository | Commits on `main` |
| No leftover paid resources | [Costs](#costs) | One paid dyno, stopped with `heroku ps:scale web=0` |
| Infrastructure as code | Terraform in [infra](../infra) | CI runs `terraform validate`. On the live services, `terraform plan` imports the app, the dyno, the Neon project and the database and changes nothing but the config vars Heroku does not return on import |

## Resources

Everything that runs or is billed for this project.

| Resource | Provider and region | Settings | Cost per month |
|---|---|---|---|
| App `unwalked-api` | Heroku, `eu` | Container stack, image built from the `Dockerfile` through [heroku.yml](../heroku.yml), no add-ons | |
| Web dyno | Heroku | One Basic dyno, 512 MB RAM, always on, `dotnet Unwalked.Api.dll` | $7, paid from the GitHub Student Developer Pack credit |
| Config vars | Heroku | `ConnectionStrings__Unwalked`, `Jwt__SigningKey`, `Hosting__RequireHttps` | |
| TLS certificate | Heroku | Shared `*.herokuapp.com` certificate, managed by Heroku | |
| Project and database `unwalked` | Neon, AWS `eu-central-1` Frankfurt | PostgreSQL 17 with PostGIS 3.5, one branch, compute suspends after 5 minutes idle | $0, Free plan |
| Logins | Neon | `unwalked_migrator`, `unwalked_api`, `unwalked_analyst` and the group roles from `db/init/01-roles.sh` | |
| Repository | GitHub | Public, `main` is the deployed branch | $0 |
| Workflows | GitHub Actions | [CI](../.github/workflows/ci.yml) on every push, [Uptime](../.github/workflows/uptime.yml) one to four times a day | $0, public repository |
| Image | GitHub Container Registry | `ghcr.io/tuiiis/unwalked-backend`, tags `latest` and the commit hash | $0 |

Nothing else runs. The old Render service was suspended on 24.11.2026 and has no instances. Heroku Postgres was not used, because its plans in this price range give one owner login and the API needs its own restricted login.

### Screenshots

Taken on 28.11.2026.

The Heroku app runs one Basic dyno and has no add-ons.

![Heroku resources](images/cloud/heroku-resources.png)

It lives in the Europe region on the container stack and is linked to this repository.

![Heroku settings](images/cloud/heroku-settings.png)

Every push to `main` deploys automatically, but only after the GitHub checks pass.

![Heroku deploy](images/cloud/heroku-deploy.png)

The Neon project runs in AWS Europe Central 1 on the Free plan.

![Neon project](images/cloud/neon-project.png)

The database has separate logins for migrations, the API and analysis, next to the group roles they inherit from.

![Neon roles](images/cloud/neon-roles.png)

The CI run of 28 November 2026, with all five jobs passed.

![GitHub Actions run](images/cloud/github-actions.png)

The public image in GitHub Container Registry, tagged `latest` and with the commit hash.

![GitHub Container Registry](images/cloud/github-packages.png)

## Configuration

The application reads all settings from environment variables. No path, host or secret is hard coded.

| Variable | Where it is set | Purpose |
|---|---|---|
| `ConnectionStrings__Unwalked` | Heroku config var | Neon host, database, login `unwalked_api`, `SSL Mode=Require` |
| `Jwt__SigningKey` | Heroku config var | 48 random bytes from `openssl rand`, signs access tokens |
| `Hosting__RequireHttps` | Heroku config var | `true` redirects plain HTTP to HTTPS and sends HSTS |
| `Google__ClientId` | Heroku config var | Web client id that Google ID tokens must be issued for. Not a secret. Empty turns Google sign-in off |
| `PORT` | Heroku, automatic | The port the container listens on |

## Network and security

| Measure | How |
|---|---|
| Encryption in transit | The Heroku router terminates TLS. With `Hosting__RequireHttps` plain HTTP answers `307` to the HTTPS address and HTTPS answers carry `Strict-Transport-Security`. The API reaches Neon only over TLS |
| Exposed ports | Only the Heroku router is public. The dyno has no public port of its own, Neon accepts only TLS connections with a password |
| Least privilege in the database | The API logs in as `unwalked_api`: read on the catalogue, insert on accounts, shares, feedback and loaded areas, delete only on accounts and shares. It cannot change the schema or delete places, which an integration test checks. Migrations run as `unwalked_migrator` from a laptop, never from the dyno |
| Least privilege in CI | Workflows get a read-only token. Only the image job may write packages, and it pushes only on `main` |
| Secrets | Heroku config vars and the local `.env.neon`, which git ignores. The repository history was scanned for secrets before it was made public on 24.11.2026 |
| Container | Runs as the non-root `app` user of the official .NET image |
| Dependencies | CI fails on any NuGet package with a known vulnerability |
| Accounts | Passwords are hashed with PBKDF2. A user can delete the account and its shares through `DELETE /api/v1/account` |

## Monitoring and logs

| What | How |
|---|---|
| Logs | Every line is a compact JSON event from Serilog with level, path, status, duration and trace id. Read with `heroku logs -a unwalked-api --tail` |
| Health | `/health` checks that the API can query the database |
| Uptime alert | The Uptime workflow calls `/health`, a catalogue query and the HTTP redirect one to four times a day. The first two checks are retried three times. The schedule asks for a run every 30 minutes, but GitHub delays and skips scheduled runs, and from 29.11 to 02.12.2026 they came 5 to 20 hours apart. A failed run is mailed to the repository owner by GitHub |
| Automatic restart | Heroku restarts a crashed dyno on its own and replaces each dyno once a day. Neon resumes a suspended compute on the next connection |

## Fault tolerance test

On 28.11.2026 the production dyno was restarted with `heroku ps:restart web -a unwalked-api` while a script called `/health` once a second.

| Time, UTC | Event |
|---|---|
| 19:20:32.36 | Restart requested, state `up` to `starting` |
| 19:20:33.42 | Heroku sends SIGTERM |
| 19:20:34.19 | The API shuts down cleanly, exit status 0 |
| 19:20:35.43 | New process starts |
| 19:20:37.25 | State `up` |

The new process was up in 4.9 seconds. None of the health checks failed, because the router holds incoming requests while the dyno boots. The first catalogue query after the restart answered `200` in 1.4 seconds. The same holds for every deploy, which also starts a fresh container.

## Scaling

The API is stateless: tokens are self-contained and the output cache only speeds up repeated searches, so more copies can run side by side. A Basic dyno runs as a single copy without autoscaling, which is enough for one mobile app during the thesis study. Scaling out needs Standard dynos: `heroku ps:type web=standard-1x`, then `heroku ps:scale web=2`.

## Costs

| Item | Per month |
|---|---|
| Heroku Basic dyno | $7, from the Student Pack credit of $13 per month |
| Neon Free plan | $0 |
| GitHub repository, Actions, Container Registry | $0 |
| Total paid by the project | $0 |

The dyno is the only billed resource. Stopping it with `heroku ps:scale web=0` brings the cost to zero while keeping the app and its settings.

## Reproducing the environment

| Piece | File |
|---|---|
| Image | [Dockerfile](../Dockerfile), [heroku.yml](../heroku.yml) |
| Heroku app, dyno, config vars, Neon project and database | [infra](../infra), Terraform |
| Database roles, schema, reference data, catalogue | [tools/deploy-neon.sh](../tools/deploy-neon.sh), migrations in `src/Unwalked.Infrastructure/Persistence/Migrations` |
| Pipeline | [.github/workflows](../.github/workflows) |
| Whole stack on one machine | [docker-compose.yml](../docker-compose.yml) |
| Step by step | [Deployment](deployment.md) |

Terraform describes the Heroku app, its dyno and config vars, the Neon project and the `unwalked` database. It reads the Heroku and Neon API keys from `HEROKU_API_KEY` and `NEON_API_KEY` and the two secrets from a git-ignored `terraform.tfvars`. Two things stay outside it because neither provider can manage them. The link between Heroku and GitHub with "Wait for CI to pass" is set once in the Heroku dashboard. Roles inside the database belong to PostgreSQL itself and are created by `tools/deploy-neon.sh`.

The state is kept locally next to the configuration and is git-ignored, because it holds the config vars. The Neon project and database refuse to be destroyed by Terraform, so a wrong plan cannot drop the data.
