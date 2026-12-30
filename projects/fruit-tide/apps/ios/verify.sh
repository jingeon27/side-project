#!/bin/sh
set -eu
cd "$(dirname "$0")"
mkdir -p .data
swiftc -frontend -parse Popo/*.swift
swiftc -swift-version 5 -warnings-as-errors Popo/GameSession.swift Tests/WebKitSmoke.swift -o .data/webkit-smoke
exec .data/webkit-smoke "$@"
