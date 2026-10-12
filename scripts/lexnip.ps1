# Compatibility entry point; Run.ps1 owns the development workflow.
param([switch]$AgentChecks, [switch]$Smoke, [switch]$SelectionSmoke, [switch]$NoBuild)
& (Join-Path $PSScriptRoot '../Run.ps1') -AgentChecks:$AgentChecks -Smoke:$Smoke -SelectionSmoke:$SelectionSmoke -NoBuild:$NoBuild
