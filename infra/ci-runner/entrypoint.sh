#!/bin/bash
set -euo pipefail
rm -f /var/run/docker.pid /var/run/docker.sock /var/run/docker/containerd/containerd.pid
dockerd > /var/log/dockerd.log 2>&1 &
for _ in $(seq 60); do docker info > /dev/null 2>&1 && break; sleep 1; done
docker info > /dev/null
cd /runner
if [ ! -f .runner ]; then
  token_file=/run/runner-registration-token
  until [ -s "$token_file" ]; do sleep 2; done
  ./config.sh --unattended --replace \
    --url "${RUNNER_REPOSITORY_URL}" \
    --token "$(tr -d '[:space:]' < "$token_file")" \
    --name "${RUNNER_NAME}" \
    --labels agendamentos-ci \
    --work /runner/_work
  rm -f "$token_file"
fi
exec ./run.sh
