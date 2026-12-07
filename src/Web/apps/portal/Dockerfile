# syntax=docker/dockerfile:1
# Build context: src/Web   (docker build -f apps/portal/Dockerfile src/Web)

# ---- build ----
FROM node:22-alpine AS build
WORKDIR /web

ARG VITE_OIDC_AUTHORITY=https://idstaging.moec.gov.ae
ARG VITE_OIDC_CLIENT_ID=dsp-portal
ARG VITE_OIDC_SCOPE="openid profile email emiratesId dsp-api"
ARG VITE_OIDC_ACR_VALUES=
ARG VITE_CATALOG_SOURCE=api
ARG VITE_AUTH_MODE=oidc
# dev: persona sign-in with gateway dev tokens (pre-production only, behind SITE_PASSWORD)
ENV VITE_AUTH_MODE=$VITE_AUTH_MODE
ENV VITE_OIDC_AUTHORITY=$VITE_OIDC_AUTHORITY \
    VITE_OIDC_CLIENT_ID=$VITE_OIDC_CLIENT_ID \
    VITE_OIDC_SCOPE=$VITE_OIDC_SCOPE \
    VITE_OIDC_ACR_VALUES=$VITE_OIDC_ACR_VALUES \
    VITE_CATALOG_SOURCE=$VITE_CATALOG_SOURCE

# Workspace manifests first for layer caching
COPY package.json package-lock.json tsconfig.base.json .oxlintrc.json ./
COPY packages/ui/package.json packages/ui/
COPY packages/shared/package.json packages/shared/
COPY apps/portal/package.json apps/portal/
COPY apps/backoffice/package.json apps/backoffice/
RUN npm ci --no-audit --no-fund

COPY packages packages
COPY locales locales
COPY apps/portal apps/portal
RUN npm run build -w @dsp/portal

# ---- runtime ----
FROM nginx:alpine AS runtime
RUN apk add --no-cache apache2-utils
ENV GATEWAY_UPSTREAM=http://gateway:8080
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --chmod=755 nginx/10-site-password.sh /docker-entrypoint.d/10-site-password.sh
COPY --from=build /web/apps/portal/dist /usr/share/nginx/html
EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
