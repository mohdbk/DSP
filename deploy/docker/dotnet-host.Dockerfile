# syntax=docker/dockerfile:1
# One image recipe for every .NET host (build context: the repository root):
#   docker build -f deploy/docker/dotnet-host.Dockerfile --build-arg PROJECT=src/Hosts/Dsp.Delivery.Host/Dsp.Delivery.Host.csproj --build-arg APP=Dsp.Delivery.Host .
# Hosts: src/Hosts/Dsp.Platform.Host (Dsp.Platform.Host), src/Hosts/Dsp.Delivery.Host (Dsp.Delivery.Host),
#        src/Services/Workflow/Dsp.Workflow.Api (Dsp.Workflow.Api), src/Gateway/Dsp.Gateway (Dsp.Gateway).

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
ARG APP
WORKDIR /repo
COPY Directory.Build.props Directory.Packages.props ./
COPY src src
# The localization seed embeds src/Web/locales; nothing else from the web workspace is needed.
# The native launcher has the app's DLL name built in, so a copy named "entry" starts the right host. The app starts
# without a shell on purpose: sh drops variables whose names contain "-" (ConnectionStrings__registry-db).
RUN dotnet publish "$PROJECT" -c Release -o /app && cp "/app/$APP" /app/entry

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_ROOT=/usr/share/dotnet \
    DOTNET_RUNNING_IN_CONTAINER=true
WORKDIR /app
COPY --from=build /app .
# Elsa keeps its startup lock files in App_Data; the app runs as a non-root user, so that folder must be writable.
RUN mkdir -p /app/App_Data && chown "$APP_UID" /app/App_Data
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["/app/entry"]
