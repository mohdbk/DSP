# Deploying a preview to Railway

A pre-production preview of the whole platform on [Railway](https://railway.com). There is no real UAE PASS or staff
identity provider yet, so the preview uses **dev sign-in** (pick a persona) and is closed with a **site password**.
Do not put real data in it.

## Services

| Service (private name) | Source | Port | Volume | Notes |
|---|---|---|---|---|
| `sql` | image `mcr.microsoft.com/mssql/server:2022-latest` | 1433 | `/var/opt/mssql` | `ACCEPT_EULA=Y`, `MSSQL_PID=Developer`, `MSSQL_SA_PASSWORD`; 2 GB+ memory |
| `messaging` | image `rabbitmq:4-management-alpine` | 5672 | `/var/lib/rabbitmq` | `RABBITMQ_DEFAULT_USER/PASS`, `RABBITMQ_NODENAME=rabbit@localhost` (stable data across deploys) |
| `seaweedfs` | `deploy/docker/seaweedfs.Dockerfile` | 8333 | `/data` | S3 file storage |
| `smtp` | image `axllent/mailpit` | 1025 | | catches every email (not exposed) |
| `gotenberg` | `deploy/docker/gotenberg.Dockerfile` | 3000 | | PDFs |
| `clamav` | `deploy/docker/clamav.Dockerfile` | 3310 | `/var/lib/clamav` | ~1.5 GB memory; downloads signatures on first start |
| `platform`, `delivery`, `workflow`, `gateway` | `deploy/docker/dotnet-host.Dockerfile` | 8080 | | build args `PROJECT`, `APP` (see the Dockerfile) |
| `portal`, `backoffice` | `src/Web/apps/{app}/Dockerfile`, root directory `src/Web` | 80 | | public domains; `SITE_PASSWORD`, `GATEWAY_UPSTREAM`, build arg `VITE_AUTH_MODE=dev` |

Only `portal` and `backoffice` have public domains. Everything else talks over the private network
(`<service>.railway.internal`).

## Variables of the .NET hosts

* `ASPNETCORE_ENVIRONMENT=Development`: dev tokens are only accepted in Development.
* `Auth__DevTokens__Enabled=true`, `Auth__DevTokens__Issuer`, `Auth__DevTokens__Audience`, and a **random**
  `Auth__DevTokens__SigningKey`. The key in `src/Aspire/Dsp.AppHost/appsettings.json` is public: never reuse it.
* `Auth__Citizen__*`, `Auth__Staff__*`, `Localization__*`: as in the AppHost's `appsettings.json`.
* Connection strings (as the AppHost gives them locally):
  `ConnectionStrings__{module}-db` (platform: localization, access, content, reference, notifications → `dsp_platform`;
  delivery: catalog, applications, documents, payments, registry → `dsp_delivery`; workflow: `workflow-db` →
  `dsp_workflows`), `ConnectionStrings__messaging` (`amqp://…@messaging.railway.internal:5672`),
  `ConnectionStrings__storage` (`Endpoint=http://seaweedfs.railway.internal:8333;AccessKey=…;SecretKey=…`),
  `ConnectionStrings__smtp` (`Endpoint=smtp://smtp.railway.internal:1025`), `ConnectionStrings__clamav`
  (`tcp://clamav.railway.internal:3310`), `Services__Gotenberg` (`http://gotenberg.railway.internal:3000`).
* Service discovery: `services__{module}__http__0=http://{host}.railway.internal:8080` for every module, on every host
  and on the gateway.

Databases and schemas are created by the hosts at start (each module migrates its own schema).
