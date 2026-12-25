#!/usr/bin/env bash
set -e

echo "===================================================="
echo "  Mini-PLM & BOM Manager (.NET 8 Web API)"
echo "===================================================="
echo ""
echo "Running xUnit tests first..."
dotnet test MiniPlmBomManager.sln --no-restore
echo ""
echo "Starting API & Web Dashboard on port 5180..."
echo "  Dashboard: http://localhost:5180"
echo "  Swagger:   http://localhost:5180/swagger"
echo ""
cd src/MiniPlm.Api
exec dotnet run --no-launch-profile --urls "http://0.0.0.0:5180"
