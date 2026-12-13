# Lightsail Compose stack

This stack is a separate deployment target; it does not change the Elastic Beanstalk Compose file. In Coolify, configure a Docker Compose resource for `docker/lightsail/docker-compose.yml` and turn off deploy-on-push. Select Custom (None) for the Coolify server proxy and stop its integrated proxy so the app can bind directly to host port 443 and Certbot can bind port 80. Coolify still manages the resource's environment variables and deployment trigger. The dashboard remains available on port 8000, but keep that port and its realtime/terminal ports private. For an HTTPS dashboard URL without competing for the app's ports, use Tailscale Serve for private admin access or Cloudflare Tunnel with Access for a protected hostname; neither needs to proxy app traffic.

## Secure the Coolify dashboard with Cloudflare Tunnel

1. Install `cloudflared` on the Lightsail host and create a named tunnel in Cloudflare Zero Trust. The daemon makes outbound connections to Cloudflare; it does not require public inbound ports. If outbound traffic is restricted, allow the tunnel's documented egress on port 7844.
2. Create a Cloudflare Access self-hosted application and an allow policy for the administrators before publishing the hostname. Otherwise, a published tunnel route is reachable by anyone.
3. Add a tunnel route such as `coolify.example.org` to `http://127.0.0.1:8000` when `cloudflared` runs on the host. In Coolify Settings > General, set the instance URL to `https://coolify.example.org`. Let Cloudflare handle the browser-facing HTTPS redirect; disable Coolify's own HTTP-to-HTTPS redirect if it causes a loop through the HTTP origin.
4. In the Lightsail IPv4 firewall, allow inbound TCP 443 for the app (or only Cloudflare source ranges when its DNS record is proxied), TCP 80 for Certbot HTTP-01 validation/renewal, and TCP 22 only from the admin IP. Do not allow inbound TCP 8000, 6001, or 6002; do not allow PostgreSQL 5432 or Redis 6379. No inbound rule is needed for the tunnel.
5. Also bind Coolify's published dashboard/realtime/terminal ports to `127.0.0.1` with the Coolify Compose override supported by the installed version. Keep the Lightsail firewall rule as the outer block: Docker-published ports can bypass host UFW rules. Verify the dashboard, live updates, and terminal through the protected hostname before closing direct access.

If Cloudflare Access protects the dashboard hostname used by GitHub Actions, create a Service Auth policy and store its service-token values as the GitHub `production` Environment secrets `CF_ACCESS_CLIENT_ID` and `CF_ACCESS_CLIENT_SECRET`. The workflow sends those headers as well as Coolify's API bearer token. Leave these secrets unset when the Coolify API hostname is not behind Access. Cloudflare Access protects dashboard sign-in; Coolify's API token separately authorizes deployment and status requests.

Set these variables in the Coolify resource before the first deployment:

- `APP_IMAGE_TAG` (optional; defaults to `latest`)
- `APP_DOMAIN`, `TLS_CERT_NAME`, and `CERTBOT_EMAIL` (Kestrel TLS certificate)
- `POSTGRES_MAJOR` (required; set to the confirmed production RDS PostgreSQL major version)
- `POSTGRES_DB`
- `POSTGRES_ADMIN_USERNAME` and `POSTGRES_ADMIN_PASSWORD` (bootstrap/database administration only)
- `APP_DB_USERNAME` and `APP_DB_PASSWORD` (application role, created on first database initialization)
- `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY`, `AWS_BUCKET`, and `AWS_REGION`
- `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, and `SMTP_PASSWORD`
- `STRIPE_API_KEY`
- `TELEMETRY_EXPORTER` and, when using Azure telemetry, `TELEMETRY_AZURE_CONNECTION_STRING`

Keep production values in Coolify, not in this repository. The public app URL terminates TLS in Kestrel directly. Certbot binds port 80 for HTTP-01 issuance and renewal; Kestrel serves HTTPS directly on port 443, using the shared certificate volume. Kestrel watches certificate files and reloads updated certificates. Point the app hostname to the Lightsail static IP and keep ports 80/443 available to the certificate authority and clients. The direct host port mapping bypasses Coolify's proxy and disables Coolify rolling updates, so a redeploy may briefly interrupt app traffic. `AWS_BUCKET` is used by the application for uploaded files when S3 blob storage is enabled; it is not needed by Coolify to pull or deploy the image. Use a separate Coolify test resource with a separate test bucket and non-live Stripe/SMTP settings during rehearsal. The Postgres volume is mounted at the parent directory and `PGDATA` is set to the versioned path so it matches the official Postgres image layout across major versions; `POSTGRES_MAJOR` must match the confirmed RDS major. The Postgres init script runs only when the data volume is empty. Existing databases need a deliberate role/grant migration; changing these variables does not change credentials in an initialized volume. PostgreSQL and Redis have no published host ports.

For CI deployment, add `COOLIFY_DEPLOY_WEBHOOK` and a resource-scoped `COOLIFY_API_TOKEN` to the GitHub `production` Environment. The token must have `deploy` and `read` permissions for CI to poll the returned deployment UUID until it finishes. Set `COOLIFY_API_BASE_URL` (the Coolify URL ending in `/api/v1`) as an Environment variable. Setting `COOLIFY_DEPLOY_ENABLED` to `true` adds a Coolify deployment after each successful ECR publish and waits for the deployment status to finish. Elastic Beanstalk continues to deploy by default; set `EB_DEPLOY_ENABLED` to `false` to disable its deployment steps. These switches are independent, so either or both targets can deploy. Use trial data and a nonproduction hostname for Lightsail during the parallel-deployment phase. The two stacks have separate databases, so do not send production users to both or enable writes against both. After rehearsal and the agreed cutover, point production traffic to Lightsail and disable EB deployments when ready.
