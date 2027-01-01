#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"

image=mcr.microsoft.com/mssql/server:2022-latest
docker image inspect "$image" >/dev/null 2>&1 || docker pull "$image"
export MSSQL_SA_PASSWORD="Aa1!$(openssl rand -hex 24)"
volume=$(docker volume create)
container=
cleanup() {
    if [[ -n "$container" ]]; then docker rm -f "$container" >/dev/null; fi
    docker volume rm "$volume" >/dev/null
}
trap cleanup EXIT

query() {
    docker exec "$container" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -l 2 -Q "$1"' _ "$1"
}

start() {
    container=$(docker run -d -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e MSSQL_SA_PASSWORD \
        -e MSSQL_COLLATION=SQL_Latin1_General_CP1_CI_AS -p 127.0.0.1::1433 \
        -v "$volume:/var/opt/mssql" "$image")
    local probe=${1:-SELECT 1}
    for attempt in {1..60}; do
        if query "$probe" >/dev/null 2>&1; then return; fi
        sleep 2
    done
    echo "SQL Server did not become ready" >&2
    exit 1
}

start
port=$(docker port "$container" 1433/tcp)
EMPLOYEE_SQL_TEST_PORT="${port##*:}" dotnet test EmployeeManagement.API.Tests \
    --filter 'Category=SqlServer'
probe="IF (SELECT COUNT(*) FROM EmployeeRace.dbo.Employees WHERE Email='sample@example.test') <> 1 THROW 50001, 'Missing employee', 1;"
query "$probe"
docker stop -t 30 "$container" >/dev/null
docker rm "$container" >/dev/null
container=
start "$probe"
echo "Employee persisted across SQL Server container recreation"
