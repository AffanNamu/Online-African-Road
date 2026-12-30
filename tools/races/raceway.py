#!/usr/bin/env python3
"""Writes the race ground's world file (Assets/_Project/Resources/Routes/ng-kano-raceway.route.json). docs/RACES.md says what stands where.

The race ground is a place of its own outside the city: one wide strip with four race lanes side by side, stands at the start and the finish, a pit yard, a car park and the savanna round it.
Run it again after a change: python3 tools/races/raceway.py   (--check: fails when the file is not what this script writes)
"""
import json, sys
from pathlib import Path

OUT = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/Routes/ng-kano-raceway.route.json"
START, FINISH = 300.0, 2300.0      # the lines, as in NetCore/RaceModel.cs (a test compares them)
PROFILE = "race_strip"

points = [(0, 0), (400, 0), (900, 2), (1400, 16), (1900, 48), (2400, 98), (2900, 160), (3350, 222)]      # one long, easy bend: the field ahead stays in view


def plate(i, name, s, lateral, width, depth, surface="concrete", props=(), marks=()):
    return dict(id=i, name=name, corridor="", s=s, lateral=lateral, forward=0.0, widthM=width, depthM=depth, yawDeg=0.0, surface=surface, kerb="none", kerbHeight=0.12, heightOffset=0.0, dropRoadKerb=False, entrances=[], marks=list(marks), props=list(props))


def on(i, prop, x, z, yaw, text=""):
    return dict(id=i, prop=prop, text=text, x=float(x), z=float(z), yawDeg=float(yaw), scale=1.0)


def rule(i, prop, side, lo, hi, a, b, presence=1.0, **k):
    r = dict(id=i, prop=prop, zones="", profiles="", side=side, sFrom=0.0, sTo=0.0, offsetMin=lo, offsetMax=hi, spacingMin=a, spacingMax=b, presence=presence, scaleMin=1.0, scaleMax=1.0, yawJitterDeg=0.0, faceRoad=True, fixedDensity=False, exclusionMargin=-1.0)
    r.update(k)
    return r


FACE_LEFT, FACE_RIGHT = -90, 90      # a building right of the strip looks left at it, and the other way round
pit = [on(f"pit_{k}", "rg_ngn_auto_workshop_a", -4, -78 + k * 26, FACE_RIGHT) for k in range(4)] + [on("race_shop", "kano_car_showroom_a", -2, 54, FACE_RIGHT)]
cars = [on(f"cars_{r}_{k}", "aro_car_parked_set_a", -12 + r * 9, -48 + k * 19, 90) for r in range(4) for k in range(6)]
food = [on(f"stalls_{k}", "rg_ngn_roadside_stalls_a", 0, -36 + k * 24, FACE_LEFT) for k in range(4)]

spec = dict(
    schemaVersion=3, routeId="ng-kano-raceway", name="Kano Raceway (the race ground outside the city)", seed=2612,
    meta={"country": "NG", "from": "Pit yard", "to": "End of the run-off", "status": "prototype", "worldMapRouteId": "kaduna-kano", "realRoadKm": 3.3, "gameLengthKm": 3.4,
          "gameCoverage": "A place made for the game: a race ground in the savanna outside Kano. It is not a real place and no real race track is copied.", "elevationSource": "design", "notes": "Written by tools/races/raceway.py. Races only (NetCore/RaceModel.cs); no traffic, no jobs."},
    terrain=dict(baseElevation=0.0, trendX=0.0, trendZ=0.0, hillAmplitude=2.2, hillWavelength=900.0, detailAmplitude=0.12, detailWavelength=60.0, maxEmbankmentSlope=0.3, minBlendDistance=12.0, materialByZone=""),
    profiles=[dict(id=PROFILE, roadClass="", lanesPerDirection=2, laneWidth=4.5, medianWidth=0.0, centreLine="none", centreLineColor="white", shoulderWidth=3.0, innerShoulderWidth=0.0, vergeWidth=6.0, camberPercent=0.8, edgeBarrier="none",
                   ditchWidth=2.0, ditchDepth=0.0, laneLineDash=3.0, laneLineGap=6.0, kerbHeight=0.0, kerbPaint="none", sidewalkWidth=0.0, drainWidth=0.0, medianStyle="jersey")],
    controlPoints=[dict(id=f"cp{i:02d}", name="", x=float(x), z=float(z), elevation=0.0, zone="rural", surface="good", profile=PROFILE) for i, (x, z) in enumerate(points)],
    bridges=[], junctions=[],
    propRules=[
        rule("lights_right", "aro_streetlight_arm_single_a", "right", 0.5, 0.6, 40, 40, fixedDensity=True, exclusionMargin=0.2),
        rule("lights_left", "aro_streetlight_arm_single_a", "left", 0.5, 0.6, 40, 40, fixedDensity=True, exclusionMargin=0.2),
        rule("trees_shade", "rg_ngn_tree_large_shade_a", "both", 34, 118, 26, 60, 0.8, scaleMin=0.8, scaleMax=1.25, yawJitterDeg=180.0),
        rule("trees_a", "rg_ngn_tree_street_broadleaf_a", "both", 28, 120, 22, 52, 0.8, scaleMin=0.75, scaleMax=1.3, yawJitterDeg=180.0),
        rule("trees_b", "rg_ngn_tree_street_broadleaf_b", "both", 40, 118, 24, 58, 0.8, scaleMin=0.8, scaleMax=1.35, yawJitterDeg=180.0),
        rule("bushes", "bush", "both", 12, 90, 9, 24, 0.7, scaleMin=0.6, scaleMax=1.5, yawJitterDeg=180.0),
    ],
    props=[], traffic=dict(densityScale=0.0, speedLimitScale=1.0, vehicleMix=[], network=False),
    waypoints=[dict(id="wp_start", name="Start", kind="district", s=START), dict(id="wp_finish", name="Finish", kind="district", s=FINISH)],
    symbols=[],
    sites=[
        plate("pit_yard", "Pit yard", 250.0, -39.0, 40.0, 190.0, "asphalt", pit),
        plate("stand_start", "Stand at the start", 285.0, 34.0, 28.0, 130.0),
        plate("food_court", "Food stalls", 285.0, 60.0, 20.0, 110.0, "paving", food),
        plate("car_park", "Car park", 285.0, 94.0, 44.0, 130.0, "gravel", cars),
        plate("stand_finish_right", "Stand at the finish, right", 2290.0, 34.0, 28.0, 130.0),
        plate("stand_finish_left", "Stand at the finish, left", 2290.0, -34.0, 28.0, 130.0),
    ],
)
text = json.dumps(spec, ensure_ascii=False, separators=(",", ":")) + "\n"
if "--check" in sys.argv:
    sys.exit(0 if OUT.exists() and OUT.read_text(encoding="utf-8") == text else "the race ground's file is out of date: run tools/races/raceway.py")
OUT.write_text(text, encoding="utf-8"); print(OUT, len(text), "bytes")
