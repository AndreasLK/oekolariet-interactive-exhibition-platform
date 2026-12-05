\# AuthService – Postman Integration Tests



\## Coverage



\- Login and credential validation

\- Refresh token rotation

\- Replay protection

\- Cookie security and absolute session expiry

\- Logout and idempotency

\- CSRF protection

\- Session isolation



\## Setup



1\. Import `Oekolariet.AuthService.v2.postman\_collection.json` into Postman.

2\. Create and select a local environment.

3\. Configure the following environment variables:



| Variable | Value |

|---|---|

| `base\_url` | `https://localhost:7185` |

| `auth\_username` | Local development account username |

| `auth\_password` | Local development account password |



4\. Start AuthService.API.

5\. Open the Collection Runner.



\## Runner Settings



\- Run type: Functional

\- Run method: Local

\- Iterations: 1

\- Run all 19 requests in their original order.

\- Disable Persist responses for a session.

\- Enable Turn off logs during run.

\- Enable Stop run if an error occurs.

\- Disable Keep variable values.

\- Enable Run collection without using stored cookies.

\- Disable Save cookies after collection run.



\## Expected Results



Verified on December 5, 2026:



\- 19 HTTP requests

\- 144 passed assertions

\- 0 failed assertions

\- 0 errors



\## Security



Never commit environment files containing credentials, actual tokens or credential-bearing request logs.



Use a local development account and run the collection locally. Successful test runs intentionally revoke the sessions created during testing.



The base URL can be changed for future Docker and YARP integration testing.



Logout and replay protection revoke refresh sessions. Previously issued JWT access tokens may remain valid until expiration.

