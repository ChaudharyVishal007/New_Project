#!/bin/bash
# Build one vehicle and render review views:  bash Tools/Vehicles/review.sh <spec_id> <out_dir> <render_dir> <views,comma>
cd "$(dirname "$0")/../.." && mkdir -p "$2" "$3"
PYTHONUNBUFFERED=1 blender -b -P Tools/Blender/build_vehicle.py -- "Tools/Vehicles/specs/$1.json" "$2" --blend "$2/$1.blend" --render "$3" --views "$4" 2>&1 | grep -E "^PARTS|^CHECK|^WARNING|^VEHICLE|^RENDERED|Error|Traceback|line [0-9]+"
