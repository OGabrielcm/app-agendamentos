#!/bin/bash
set -euo pipefail
dockerd > /var/log/dockerd.log 2>&1 &
for _ in $(seq 60); do docker info > /dev/null 2>&1 && break; sleep 1; done
docker info > /dev/null
cd /runner
if [ ! -f .runner ]; then
  token_file=/run/runner-registration-token
  for _ in $(seq 300); do [ -s "$token_file" ] && break; sleep 1; done
  ./config.sh --unattended --replace \
    --url "${RUNNER_REPOSITORY_URL}" \
    --token "$(cat "$token_file")" \
    --name "${RUNNER_NAME}" \
    --labels agendamentos-ci \
    --work /runner/_work
  rm -f "$token_file"
fi
exec ./run.sh
