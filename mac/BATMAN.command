#!/bin/bash
# Batman: Arkham Knight. Po spusteni pretiahni do okna priecinok s dumpom (CUSA00135) a stlac Enter.
cd "$(dirname "$0")" || exit 1
./PS5Cestiny batman "$@"
