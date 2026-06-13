#!/usr/bin/env bash

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
LOG_DIR="${SCRIPT_DIR}/runtime"
LOG_FILE="${LOG_DIR}/triply-api.log"

mkdir -p "${LOG_DIR}"
touch "${LOG_FILE}"

export ASPNETCORE_ENVIRONMENT="${ASPNETCORE_ENVIRONMENT:-Development}"
export ASPNETCORE_URLS="${ASPNETCORE_URLS:-http://127.0.0.1:5070}"
export TRIPLY_Database__Host="${TRIPLY_Database__Host:-127.0.0.1}"
export TRIPLY_Database__Port="${TRIPLY_Database__Port:-55432}"
export TRIPLY_Database__Password="${TRIPLY_Database__Password:-change-me-local}"
export TRIPLY_Observability__OpenTelemetry__Enabled="${TRIPLY_Observability__OpenTelemetry__Enabled:-true}"
export TRIPLY_Observability__OpenTelemetry__OtlpEndpoint="${TRIPLY_Observability__OpenTelemetry__OtlpEndpoint:-http://localhost:4317}"

cd "${PROJECT_ROOT}"

echo "Writing Triply API logs to ${LOG_FILE}"
echo "Starting TriplyAPI with OpenTelemetry metrics, traces, and JSON logs enabled..."
echo "Listening on ${ASPNETCORE_URLS}"

dotnet run --project TriplyApi.csproj --no-launch-profile 2>&1 | tee -a "${LOG_FILE}"
