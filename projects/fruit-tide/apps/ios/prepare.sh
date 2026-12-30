#!/bin/sh
set -eu
cd "$(dirname "$0")"
(cd ../web && yarn build:offline)
cp ../web/.data/popo-island.html Popo/popo-island.html
