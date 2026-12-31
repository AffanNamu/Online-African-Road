# The weather and the petrol stations of each city

Asked for by the owner in the engineering directive of 27 December 2026 (section I: day and night, rain and changing weather, city-specific environments).

- `NetCore/CityWeather.cs` works out rain, cloud and harmattan dust from the city, the calendar and the clock (UTC). Nothing is downloaded and no server is asked, so every player in a street sees the same weather.
- Five climates: coast (Lagos), delta (Port Harcourt), middle (Abuja, Lokoja), plateau (Jos), north (Kano, Kaduna, Yola, Mubi, Jalingo). The monthly shares are design values that follow Nigeria's seasons, not measurements.
- Rain comes in spells of 20 minutes with a soft start and end. A wet road is darker, shines and holds less (the rule that was already in `WeatherSystem`: `VehicleDefinition.rainGripPenalty`).
- Dust brings a tan haze and a weaker, warmer sun, also to routes without a haze of their own. On a dry, clear day every road looks as before.
- The low quality setting draws a third of the drops.
- Open ground between streets is filled with the houses of each city (`citygen.infill`), and Kano's buildings stand on every quality setting.
- Petrol stations: every city has five to nine with working pumps (`citygen.fuel`), Kano has twenty; until 29 December 2026 only Kano had any.
- Test pages keep their fixed weather. `?smoke=drive&weather=live` shows the city's own weather, `weather=dust` the dust at its strongest.
