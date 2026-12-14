#!/bin/bash

# Add execute permission and run ServerPicker+ cleanly while preserving desktop session environment variables.
# Do NOT invoke directly with `sudo ./ServerPickerPlus` because xdg-open / tray integration require user env vars.

cd -- "$(dirname -- "$0")" || exit 1
sudo chmod +x ServerPickerPlus

./ServerPickerPlus "$@"
