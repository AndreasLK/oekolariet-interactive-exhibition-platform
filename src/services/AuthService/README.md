\# AuthService



Authentication and account administration for the

Oekolariet Interactive Exhibition Platform.



\## Responsibilities



\- Employee authentication using ASP.NET Core Identity.

\- JWT access token issuance and validation.

\- Refresh token rotation and replay detection.

\- Session management and revocation.

\- Account, role and permission administration.

\- Persistent SQLite storage.



\## Architecture



AuthService follows Domain-Centric Design, DDD,

SOLID and Clean Architecture principles.



| Project | Responsibility |

|---|---|

| Domain | Accounts, roles, permissions and business rules |

| Application | Use cases and application contracts |

| Infrastructure | Identity, EF Core, SQLite and token implementation |

| API | REST endpoints, authentication and dependency injection |



\## Deployment environments



| Environment | Server | Public address | Image tag |

|---|---|---|---|

| Staging | Secondary | auth.vm2.maleneogandreas.dk | staging |

| Production | Primary | auth.vm1.maleneogandreas.dk | main |



Both environments use Nginx Proxy Manager and the

external Docker network `microservices-net`.



GitHub Actions builds and publishes the Docker image

to GitHub Container Registry.



\## Deployment prerequisites



\- Docker and Docker Compose.

\- Access to the appropriate container image.

\- Existing `microservices-net` Docker network.

\- Nginx Proxy Manager with HTTPS configured.

\- Environment-specific JWT signing key.

\- Persistent Docker volume.



\## Environment configuration



Copy `.env.example` to `.env` for a new installation.



```bash

cp -n .env.example .env

chmod 600 .env

```



Configure the environment-specific values before deployment.



| Variable | Description |

|---|---|

| AUTH\_IMAGE | Container image and environment tag |

| ASPNETCORE\_ENVIRONMENT | Staging or Production |

| JWT\_ISSUER | JWT issuer |

| JWT\_AUDIENCE | JWT audience |

| JWT\_SIGNING\_KEY | Base64-encoded cryptographic signing key |



The signing key must contain at least 32 bytes before

Base64 encoding.



All JWT consumers within the same environment must use

the same signing configuration.



Staging and Production must use different signing keys.



Never commit the actual `.env` file or expose signing

keys in documentation, screenshots or logs.



\## First-time deployment



Run the following commands from the AuthService

deployment directory on the target server.



Validate the configuration without printing secrets:



```bash

docker compose config --quiet

```



Pull the published container image:



```bash

docker compose pull

```



\## Initial administrator bootstrap



Normal API startup deliberately does not create an

administrator.



The first administrator must be created through an

explicit, controlled bootstrap operation.



Bootstrap is only permitted when no user accounts

exist in the database.



For Staging and Production, bootstrap additionally

requires explicit permission through:



```text

BootstrapAdmin\_\_AllowNonDevelopment=true

```



The application must be invoked with:



```text

\--bootstrap-admin

```



\### Bootstrap procedure



Perform this operation before starting the normal

AuthService container on a new installation.



The following Bash commands collect administrator

credentials interactively and pass them temporarily

to a one-off container.



The password is not displayed while typing and is

not written directly into the shell command history.



```bash

(

&#x20;   set -e



&#x20;   read -r -p "Administrator username: " BootstrapAdmin\_\_Username



&#x20;   read -r -s -p "Administrator password: " BootstrapAdmin\_\_Password

&#x20;   printf '\\n'



&#x20;   export BootstrapAdmin\_\_Username

&#x20;   export BootstrapAdmin\_\_Password



&#x20;   docker compose run --rm --no-deps \\

&#x20;       -e BootstrapAdmin\_\_AllowNonDevelopment=true \\

&#x20;       -e BootstrapAdmin\_\_Username \\

&#x20;       -e BootstrapAdmin\_\_Password \\

&#x20;       auth-api --bootstrap-admin

)

```



Expected successful output:



```text

Initial administrator created successfully.

```



The bootstrap container exits before starting an

HTTP server and is removed automatically.



The database remains in the persistent Docker volume.



The temporary shell variables are discarded when

the subshell exits.



Users with privileged Docker access can inspect

container environment variables while it is running.

Only trusted deployment administrators should

perform this operation.



\### Bootstrap security



\- No hardcoded administrator credentials.

\- No automatic administrator creation.

\- No publicly accessible bootstrap endpoint.

\- Bootstrap requires explicit authorization through

&#x20; deployment configuration in non-development environments.

\- Bootstrap refuses to run when accounts already exist.

\- Database transactions protect account initialization.

\- ASP.NET Core Identity validates and hashes passwords.

\- Bootstrap credentials must not be stored permanently

&#x20; in Docker Compose or `.env`.



Additional accounts must be created through the

authenticated Account Administration API or UI.



\## Start AuthService



After successful first-time bootstrap:



```bash

docker compose up -d

```



Inspect container status:



```bash

docker compose ps

```



Inspect startup logs:



```bash

docker compose logs --tail=100 auth-api

```



\## Database migrations



Pending EF Core migrations are applied during

container startup when:



```text

Database\_\_AutoMigrate=true

```



The database schema is updated before the HTTP

server starts accepting requests.



AuthService is deployed as a single running instance

using persistent SQLite storage.



Back up the database before production migrations.



\## Health endpoint



The container exposes an internal health endpoint:



```text

GET /health

```



| Status | Meaning |

|---|---|

| 200 OK | Database connectivity check succeeded |

| 503 Service Unavailable | Database connectivity check failed |



The endpoint does not expose account information

or database contents.



Docker periodically checks this endpoint to report

container health.



\## Persistent storage



The SQLite database is stored at:



```text

/app/data/auth.db

```



The Docker volume `auth-db-data` preserves:



\- User accounts.

\- Password hashes.

\- Roles and permission overrides.

\- Authentication sessions.

\- Consumed refresh token history.



Replacing the container does not delete the database.



Do not remove the persistent volume during normal

deployment or troubleshooting.



WARNING: `docker compose down -v` removes the

associated persistent volume and its stored data.



A persistent volume is not a substitute for backups.



\## Reverse proxy configuration



Nginx Proxy Manager terminates public HTTPS and

forwards requests to:



```text

http://auth-api:8080

```



AuthService does not publish a direct host port.



The Editor frontend additionally requires same-origin

routing of `/api/auth` to AuthService.



Preserve request paths when forwarding requests.



Public HTTPS must be enforced by Nginx Proxy Manager.



HTTPS redirection inside AuthService is disabled only

when explicitly configured behind the TLS proxy:



```text

Deployment\_\_BehindTlsProxy=true

```



The internal Docker network must remain trusted.



\## Updating an existing deployment



```bash

docker compose pull

docker compose up -d

docker compose ps

```



Do not repeat administrator bootstrap during updates.



Existing accounts and sessions remain in the

persistent database.



\## Testing



AuthService includes automated Domain, Application

and Infrastructure tests.



REST API verification is documented in:



```text

src/tests/AuthService/Postman/README.md

```



End-to-end deployment verification must include:



\- Container startup and health.

\- Database migrations.

\- Initial administrator bootstrap.

\- Rejection of repeated bootstrap attempts.

\- Login, refresh and logout.

\- Account administration and permission enforcement.

\- Database persistence after container replacement.

\- Editor authentication and authorization.

\- HTTPS and reverse proxy routing.

