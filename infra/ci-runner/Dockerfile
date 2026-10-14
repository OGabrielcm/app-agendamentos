FROM mcr.microsoft.com/playwright:v1.63.0-noble
ARG RUNNER_VERSION=2.337.0
ARG RUNNER_SHA256=70920811a4f8ad4328818682bca5c6469c1c942fab52448868071d0063816613
ENV DEBIAN_FRONTEND=noninteractive RUNNER_ALLOW_RUNASROOT=1 DOTNET_NOLOGO=true DOTNET_CLI_TELEMETRY_OPTOUT=true
RUN apt-get update \
 && apt-get install -y --no-install-recommends docker.io iptables python3 curl ca-certificates git jq unzip zip \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /runner
RUN curl -fsSL --retry 5 --retry-all-errors -o runner.tar.gz https://github.com/actions/runner/releases/download/v${RUNNER_VERSION}/actions-runner-linux-x64-${RUNNER_VERSION}.tar.gz \
 && echo "${RUNNER_SHA256}  runner.tar.gz" | sha256sum -c - \
 && tar -xzf runner.tar.gz && rm runner.tar.gz \
 && ./bin/installdependencies.sh
COPY entrypoint.sh /entrypoint.sh
ENTRYPOINT ["bash", "/entrypoint.sh"]
