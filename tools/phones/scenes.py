"""The places the pretend phones open (docs/PHONE_APPS.md). The same test addresses as in a browser (ARO.Game.SmokeMode); only an app built for a pretend phone listens to them."""
STREET = "route=ng-kano-city&corridor=fi02_street_1&start=400"
SCENES = {
    "kano": {"kano-street": f"vehicle=car_lux_01&{STREET}&hour=11", "kano-truck": f"vehicle=truck_light_01&{STREET}&hour=16.5"},
    "lagos": {"lagos-day": "vehicle=van_danfo_01&route=ng-lagos-island&start=6700&hour=10", "race": "route=ng-kano-raceway&race=street&vehicle=car_saloon_01&stage=1&hour=16"},
}


def address(query): return "aro-test://phone/?smoke=drive&quality=low&" + query
