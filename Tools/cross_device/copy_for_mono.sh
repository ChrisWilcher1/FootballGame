#!/bin/sh
# Copies a simulation folder ($1) to $2 without double.IsFinite, which Unity's Mono doesn't have when it runs by itself.
set -e
cp -R "$1" "$2"
find "$2" -name '*.cs' -exec perl -pi -e 's/double\.IsFinite\(([^()]*)\)/(($1) - ($1) == 0)/g' {} +
