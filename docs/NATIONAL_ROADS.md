# One road network for Nigeria (plan, nothing built yet)

Owner direction, 23 December 2026: after Lagos come Kaduna, Abuja and Kogi, then Yola, Mubi and others. Long jobs run between cities (Yola to Kano, Yola to Lagos), and the player chooses the road, for example out of Yola by Jos or by Jalingo.

## The real roads

| road | towns in order | source |
|---|---|---|
| A2 | Warri, Benin City, Okene, Lokoja (Kogi), Abuja, Kaduna, Zaria, Kano, Daura | NR-01, NR-02 |
| A234 | Abuja, Keffi, Akwanga (meets the A3) | NR-02, NR-03 |
| E1, A121, A232 | Lagos, Ibadan; Lagos, Shagamu, Benin City, Asaba, Onitsha, Enugu | NR-02 |
| A4 | Calabar, Ikom, Katsina-Ala, Wukari, Jalingo, Numan, Maiduguri | NR-04, NR-05 |
| A345 and the Gombe to Yola road (245 km) | Bauchi, Gombe, Kumo, Billiri, Kaltungo, Cham, Numan, Yola | NR-05, NR-06 |

So Yola has one road west to **Numan**, and the choice is made there: north-west by Gombe and Bauchi (then Jos and Kaduna, or straight on to Kano: about 634 km from Yola by road, NR-07), or south-west by Jalingo, Wukari, Makurdi and Lafia to Akwanga, Abuja, Lokoja and Lagos. Not checked yet, to be checked before anything is laid out: the towns between Bauchi, Jos and Kano, the road from Wukari by Makurdi and Lafia to Akwanga, the road from Yola to Mubi, and every distance not given above.

## How it fits the game

- A **node** is a city or a junction town; an **edge** is a stretch of road between two nodes. Every node and edge is one route file (`tools/cities`, about 50 KB packed), in its own frame.
- A route file names its **gates**: the ends of its roads that lead on, each with the next route, where the drive comes out there, and what the road sign says. At a gate the loading map comes up and shows the next map, as it does today between two areas of a city.
- A junction town with three gates is where the choice is made. Nothing else has to know about it: a long job is a start, an end and the shortest chain of gates, and the player may take any other.
- A road between cities is shortened: the towns, bridges, hills and junctions stay in their real order, the empty stretches between them are cut. How much is the owner's decision (asked, not answered).
- Jobs between cities change what the server pays and checks, so they need the live database: prepared as a migration, applied only on the owner's word.

Order: finish Lagos, then the A2 from Lagos side to Kano side (Lokoja, Abuja, Kaduna), because both ends already exist; then the east (Bauchi, Gombe, Numan, Yola, Jalingo, Mubi).

## Sources

NR-01 English Wikipedia, A2 highway (Nigeria). NR-02 English Wikipedia, Federal Highway System of Nigeria. NR-03 English Wikipedia, A234 highway (Nigeria). NR-04 English Wikipedia, A4 highway (Nigeria). NR-05 Nigerian Tribune, November 2019, on the Gombe to Numan road (it also names the Numan to Jalingo road). NR-06 English Wikipedia, A345 highway (Nigeria). NR-07 Rome2Rio, Kano to Adamawa. Read on 23 December 2026.
