-- Races and the race garage, step 1: ledger kinds (a new enum value can only be used by a later transaction, so they come in a file of their own).
alter type transaction_kind add value if not exists 'ENGINE_PURCHASE';   -- one engine step of a vehicle
alter type transaction_kind add value if not exists 'STYLE_PURCHASE';    -- paint, windows, wheels of a vehicle
alter type transaction_kind add value if not exists 'VEHICLE_SALE';      -- a vehicle sold back to the dealer
alter type transaction_kind add value if not exists 'RACE_PRIZE';        -- a finished race
alter type transaction_kind add value if not exists 'SEASON_PRIZE';      -- a season's ranking
