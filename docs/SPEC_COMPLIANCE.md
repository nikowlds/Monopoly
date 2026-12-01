# Zgodność implementacji ze specyfikacją (CLAUDE.md, punkty 1-11)

Stan: przegląd kodu i testów (Prompt 10). **Wszystkie oceny "zgodne" są "do potwierdzenia uruchomieniem"**: sesja nie ma .NET SDK, więc nic nie zostało skompilowane ani uruchomione. Potwierdzenie to `dotnet test` (w tym symulacja, patrz niżej).

## Jak uruchomić symulację

```
dotnet test --filter "FullyQualifiedName~SimulationTests"
```

- 1000 partii 4 botów (losowe, ale legalne decyzje), seedy 1..1000, równolegle. Liczbę partii zmienia zmienna środowiskowa `MONOPOLY_SIM_GAMES`.
- Po każdej akcji sprawdzane są: przepływ gotówki, posiadłości, domków, kart wyjścia i pozycji (stan po akcji musi wynikać ze zdarzeń), oraz inwarianty: jeden właściciel pola, domki tylko przy kompletnym kraju, spójny stan więzienia, zachowanie liczby kart wyjścia, gracz, który przegrał, nic nie ma, gra kończy się dokładnie wtedy, gdy został jeden gracz, oferta zakupu dotyczy wolnego pola, na którym stoi gracz.
- Legalna akcja odrzucona przez silnik, wyjątek lub zawieszenie (limit akcji i czasu) to też naruszenie. Partia zatrzymuje się na pierwszym naruszeniu; seed odtwarza je dokładnie (`TheSameSeed_PlaysTheSameGame`).
- Raport: `Monopoly.Tests\bin\Debug\net10.0\simulation-report.txt` (liczba partii, pokrycie zdarzeń: wymiany, automatyczne sprzedaże, bankructwa, więzienie, karty; naruszenia z seedem).
- Bardzo długie partie kończą się przez przycisk bankructwa botów (po 60 własnych turach rośnie szansa); raport podaje, ile partii tak się skończyło.
- Same kontrole są sprawdzone testami `InvariantCheckerTests` (celowo psują stan i oczekują wykrycia).

Wyniki (cały plik raportu albo komunikat błędu testu) wklej do Promptu naprawczego.

## Rozbieżności znalezione przeglądem (naprawione, z testami regresji)

| # | Punkt | Opis | Naprawa | Test regresji |
|---|-------|------|---------|---------------|
| 1 | 3 | `PropertyManager.GetSellPropertyProblem` sprawdzał tylko budynki na sprzedawanym polu. Gracz mógł sprzedać jedną miejscowość kraju, gdy na innej z tego kraju stały domki, więc domki zostawały bez kompletnego kraju. | Odmowa sprzedaży pola, gdy którekolwiek pole tego samego kraju ma budynki ("sell the buildings first"). Automatyczna sprzedaż nie ucierpiała (najpierw sprzedaje wszystkie budynki). | `SpecComplianceRegressionTests.SellingAProperty_IsRejectedWhileAnotherPropertyOfTheSameCountryHasBuildings`, `SellingARailroad_IsStillAllowedWhenAPropertyHasBuildings` |
| 2 | 8 | Gracz, który sam sprzedał cały majątek i dalej miał ujemną gotówkę, nie przegrywał na koniec tury (automatyczna sprzedaż nie startowała, bo "coś zrobił"), tylko po kolejnym okrążeniu. Spec: "jeśli po sprzedaży wszystkiego saldo nadal jest ujemne, gracz przegrywa". | W `EndTurn` ujemna gotówka i brak jakichkolwiek posiadłości zawsze oznaczają przegraną. | `SpecComplianceRegressionTests.PlayerWhoSoldEverythingByHand_AndIsStillInDebt_Loses` |

## Do decyzji (nie zmieniałem reguły)

**Punkt 8, decyzja użytkownika (wariant B).** Na koniec tury, jeśli saldo gracza jest nadal ujemne, gra zawsze sprzedaje automatycznie (najpierw domki/hotele, potem posiadłości od najtańszej; bez zastawiania), niezależnie od tego, co gracz zrobił ręcznie w tej turze. Przez turę gracz sam sprzedaje i zastawia, co chce. Test: `SalesAndBankruptcyTests.AutoSell_AlsoRunsWhenThePlayerSoldSomethingByHandButIsStillInDebt`, `SpecComplianceRegressionTests.PlayerWhoSoldSomethingByHand_AndIsStillInDebt_GetsTheAutomaticSaleAtTheEndOfTheTurn`.

## Punkty 1-11

Legenda: **zgodne** = kod i testy zgadzają się ze specyfikacją; "do potwierdzenia uruchomieniem" dotyczy wszystkich.

| Pkt | Wynik | Podstawa (testy / kod) |
|-----|-------|------------------------|
| 1. Plansza: 40 pól, rogi 0/10/20/30, koleje 5/15/25/35 | zgodne | `BoardValidatorTests` (liczba pól, rogi, koleje na polach 5/15/25/35, indeksy), `BoardLoaderTests.LoadFromFile_Returns40Spaces`, `LoadFromFile_SpacesHaveExpectedTypes`; `TurnEngineJailTests.LandingOnJailSpace_DoesNothing`, `LandingOnGoToJailSpace_SendsPlayerToJailForTwoTurns`. Rozmieszczenie "zgodnie z ruchem wskazówek" (Start w lewym górnym rogu) to układ widoku w kliencie (`BoardPanel`): do sprawdzenia okiem. Pola 7, 32 i 37 to na razie `Placeholder` (punkt 5: kolejne pola specjalne dojdą później). |
| 2. 22 miejscowości (5,6,6,5), ceny rosną ściśle | zgodne | `BoardValidatorTests.SideWithTooFewProperties_IsRejected`, `SideWithTooManyProperties_IsRejected`, `PriceLowerThanPreviousSpace_IsRejected`, `PriceEqualToPreviousSpace_IsRejected`; `BoardLoaderTests.LoadFromFile_HasTwentyTwoPropertiesInTwoOrThreePerCountry`. Przegląd `config/board.json`: boki 5/6/6/5, ceny 60..330 rosnące po wszystkich polach do kupienia, 8 krajów (3,2,3,3,3,3,2,3). |
| 3. Domki dopiero przy komplecie kraju, hotele | zgodne po poprawce #1 | `BuildingTests.OneOfThreeProperties_BlocksBuilding`, `WholeCountryOfThree_AllowsBuilding`, `Building_ProgressesThroughHousesToHotelAndStops`; handel: `TradeTests.PropertyFromACountryWithABuilding_CannotBeTradedEither`, `GivingAwayAPropertyOfACountry_TakesAwayTheRightToBuild`; sprzedaż: `SpecComplianceRegressionTests.SellingAProperty_IsRejectedWhileAnotherPropertyOfTheSameCountryHasBuildings`; symulacja: inwariant "domki tylko przy kompletnym kraju" po każdej akcji. |
| 4. Czynsz (miejscowości, koleje, media) | zgodne (reguła doprecyzowana przez użytkownika: cały kraj = ×2, domki 10×/15×/20×/25×, hotel 50× czynszu bez domku; hotel kosztuje 3× domek) | `RentTests.ConfiguredRents_GrowWithCountryAndWithBuildings`, `ConfiguredRailroadRents_GrowStrictly`, `BothUtilities_ChargeTheSameAmount`, `Utility_WithBothOwned_ChargesMoreThanWithOne`, `Utility_RentGrowsWithPropertiesHousesAndHotels_AndIgnoresRailroads`, `OwnerInJail_CollectsNoRent`; symulacja: przepływ gotówki z `RentPaid`. |
| 5. Pola specjalne (Start, Podatek, Karta) i rozszerzalność | zgodne | `TurnEngineMovementTests.PassingStart_GivesBonusFromRules`, `LandingExactlyOnStart_GivesBonusToo`; `TaxTests.LandingOnTax_TakesTenPercentOfCurrentCash`; `CardEffectTests`, `CardDeckTests`, `CardLoaderTests`; `SpaceTypeRegistryTests` (nowy typ pola = nowa klasa z atrybutem); symulacja: wszystkie efekty kart w `cards.json` rozliczane przez przepływ gotówki i kart wyjścia. |
| 6. Ruch, dublet, trzeci dublet | zgodne | `TurnEngineMovementTests.NormalMove_MovesBySumOfDice`, `Double_MovesAndGrantsAnotherRollInSameTurn`, `TwoDoublesInRow_StillAllowAnotherRoll`, `DoublesCounter_ResetsBetweenTurns`; `TurnEngineJailTests.ThreeDoublesInRow_SendPlayerToJailForThreeTurns`, `ThreeDoublesInRow_PlayerSitsThreeTurnsThenIsFree`. |
| 7. Więzienie (2 i 3 tury, wyjścia a-d, brak czynszu od uwięzionego) | zgodne | (a) `Card_FreesPlayerInTheTurnTheyWereJailed`, `Card_CannotBeUsedInALaterTurn`; (b) `DoubleInJail_FreesPlayerAndMovesWithoutExtraRoll`; (c) `WaitingOutTheSentence_ReleasesPlayerAfterLastTurn`, `SentenceFromGoToJailSpace_IsServedInTwoTurns`; (d) `PayingFine_FreesPlayerAndAllowsNormalRollInSameTurn`, `PayingFine_IsRejectedWithoutEnoughCash`; brak czynszu: `RentTests.OwnerInJail_CollectsNoRent`. Symulacja: spójność stanu więzienia po każdej akcji. |
| 8. Porażka, sprzedaż ręczna i automatyczna, bankructwo | zgodne po poprawce #2, jedno pytanie (patrz wyżej) | `SalesAndBankruptcyTests.AutoSell_SellsBuildingsBeforeAnyProperty`, `AutoSell_SellsPropertiesFromCheapestToMostExpensive_RegardlessOfOwnershipOrder`, `AutoSell_StopsExactlyWhenTheBalanceReachesZero`, `DebtBiggerThanAllAssets_SellsEverythingAndThePlayerLoses`, `DeclaringBankruptcy_*`; `SpecComplianceRegressionTests.PlayerWhoSoldEverythingByHand_AndIsStillInDebt_Loses`. |
| 9. Koniec gry: został jeden gracz | zgodne | `SalesAndBankruptcyTests.TwoPlayers_WhenOneLoses_TheOtherWinsAndTheGameIsOver`, `FourPlayers_TheGameEndsOnlyWhenOneIsLeft`, `OnlyOneGameOverEvent_IsProducedWhenTheGameEnds`, `AfterTheGameIsOver_EveryActionIsRejected`; symulacja: inwariant końca gry i wymóg, by każda partia się kończyła. |
| 10. Wymiana: wszystko, obie strony, atomowo, walidacja przez serwer | zgodne | `TradeTests.Accept_SwapsCashPropertiesAndJailCards_InBothDirections`, `WhenOneHalfIsInvalid_NothingMoves`, `IfExecutionFailsHalfway_BothPlayersAreRestored`, `OnlyTheTargetCanAccept`; serwer: `ServerIntegrationTests.Trade_CanBeProposedAnsweredAndRefused_AtAnyTime`; symulacja: wymiany losowe (gotówka, pole, karta) z kontrolą przepływu i kart wyjścia. |
| 11. Wartości tylko w config/, nie w kodzie | zgodne | Przegląd: w `Monopoly.Core` i `Monopoly.Server` nie ma na stałe liczb gry (ceny, kwoty, liczby pól); stałe techniczne to tylko długość nazwy gracza, długość tokenu i liczba prób kodu pokoju w serwerze. `ConfigConsistencyTests` (`ConfigFiles_FitTogether`, `TurnEngine_RefusesInconsistentSetup`), `GameRulesLoaderTests`. Wartości są oznaczone "TODO: ustalić" w `config/` i opisane w `docs/OPEN_QUESTIONS.md`. W kliencie `BoardMetrics.SpaceCount` (40) to układ widoku. |

## Czego ten przegląd nie dowodzi

- Nie uruchomiłem testów ani symulacji. "Zgodne" znaczy "kod i testy zgadzają się ze specyfikacją w przeglądzie".
- Symulacja używa tych samych sprawdzeń legalności (`PropertyManager.Get*Problem`, `TradeService.GetProblems`), które testuje, więc błąd w samym sprawdzeniu legalności wykryją dopiero inwarianty stanu, nie odmowy.
- Warstwa serwera i klienta nie jest objęta symulacją (tylko Core); serwer ma własne testy integracyjne.
