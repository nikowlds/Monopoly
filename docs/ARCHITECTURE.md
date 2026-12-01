# Monopoly: dokumentacja dla kolejnego Claude'a

Ten plik mówi, **gdzie co jest i dlaczego**. Zasady gry są w `CLAUDE.md` (specyfikacja punkty 1-11), rzeczy nierozstrzygnięte w `docs/OPEN_QUESTIONS.md`, zgodność kodu ze specyfikacją w `docs/SPEC_COMPLIANCE.md`. Zacznij od `CLAUDE.md`, potem tutaj. Granie przez sieć (Tailscale): `docs/NETWORK_PLAY.md`.

Spis: 1. Zasady pracy · 2. Mapa rozwiązania · 3. Core · 4. Config · 5. Protokół · 6. Serwer · 7. Klient · 8. Testy · 9. Specyfikacja → kod · 10. Konwencje i pułapki · 11. Jak dodać... · 12. Stan i otwarte sprawy · 13. Historia etapów

---

## 1. Zasady pracy (ważne, bo łatwo je złamać)

**Użytkownik** pisze po polsku, krótko ("Kontynuuj"). Odpowiadaj po polsku, zwięźle. Kod i identyfikatory po angielsku, teksty widoczne dla gracza po polsku. Pracuje w Visual Studio (`C:\Users\nikow\source\repos\Monopoly`), uruchamia `dotnet build` i `dotnet test` u siebie i wkleja błędy. Każdy kolejny etap przychodzi jako "Prompt N" w tej samej konwersacji.

**Środowisko Claude'a nie ma .NET SDK.** Nie uruchamiaj `dotnet`. Wszystko piszesz "na sucho": prosty C#, jawne `using`, a po napisaniu robisz przegląd statyczny (using-i, sygnatury użyte w testach, `.csproj`, brakujące implementacje interfejsów, każdy `{Binding}` w AXAML ma właściwość w ViewModelu, nawiasy zbalansowane, XML poprawny). Błędy kompilacji wychodzą dopiero u użytkownika, więc po każdym zestawie poprawek prosi się o wklejenie wyniku `dotnet build`/`dotnet test`.

**Zakończenie każdego etapu:** spakuj całość (bez `bin/`, `obj/`, `.vs/`) do `/home/claude/monopoly.zip`:
`cd /home/claude/monopoly && zip -rq ../monopoly.zip . -x '*/bin/*' '*/obj/*' '.vs/*'` i wyślij `SendUserFile`. Użytkownik kopiuje zawartość nad swój katalog. **Pułapka:** kopiowanie nad starym projektem nie usuwa plików, które w nowej wersji zniknęły. Już raz zepsuło to build (stary `Monopoly.Server/Dto/Dtos.cs` dublował typy z `Monopoly.Contracts`). Kiedy plik jest usuwany lub przenoszony, napisz użytkownikowi wprost, który plik ma skasować ręcznie.

**Zakazy i zgody** (z promptów i `CLAUDE.md`):
- Dozwolone pakiety NuGet: SignalR client, Avalonia, CommunityToolkit.Mvvm, EF Core SQLite, xUnit. Każda inna zależność, usunięcie plików, zmiana protokołu huba lub zmiana reguły (zamiast kodu) wymaga pytania do użytkownika.
- Wartości liczbowe gry tylko w `config/`, nigdy w kodzie.
- Każda reguła ma test. Błędy naprawiaj pojedynczo, z testem regresji.
- Logika zasad **nie** trafia do serwera, klienta ani ViewModeli: tylko do `Monopoly.Core`.

**Wersje pakietów** (wpisane ręcznie, sprawdzone przez użytkownika): Avalonia / Avalonia.Desktop / Avalonia.Themes.Fluent 12.1.4, CommunityToolkit.Mvvm 8.4.0, Microsoft.AspNetCore.SignalR.Client 10.0.13 (Klient i Tests), Microsoft.EntityFrameworkCore.Sqlite 10.0.10 (Serwer), xunit 2.9.3, Microsoft.NET.Test.Sdk 17.14.1, xunit.runner.visualstudio 3.1.4. Ostrzeżenie NU1903 dla `SQLitePCLRaw.lib.e_sqlite3` 2.1.11 jest celowo wyciszone w `Directory.Build.props` (brak poprawionej wersji); usuń wyciszenie, gdy pojawi się poprawka.

**Komendy lokalne:**
```
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~SimulationTests"     # 1000 partii botów
dotnet run --project Monopoly.Server
dotnet run --project Monopoly.Client                          # dwa razy, różne nazwy graczy
```

---

## 2. Mapa rozwiązania

```
Monopoly.sln
Directory.Build.props      net10.0, Nullable=enable, ImplicitUsings=disable, LangVersion=latest, wyciszenie NU1903 dla SQLite
CLAUDE.md                  specyfikacja zasad + konwencje
config/                    board.json, cards.json, rules.json, client.json (kopiowane do bin/.../config każdego projektu)
docs/                      OPEN_QUESTIONS.md, SPEC_COMPLIANCE.md, ARCHITECTURE.md (ten plik)

Monopoly.Core/             czysta logika gry. Zero zależności od UI, sieci, bazy.
Monopoly.Contracts/        DTO i nazwy protokołu wspólne dla serwera i klienta (bez logiki)
Monopoly.Server/           ASP.NET Core + SignalR + EF Core SQLite. Autorytatywny.
Monopoly.Client/           Avalonia UI, MVVM (CommunityToolkit.Mvvm). Tylko wyświetla stan z serwera.
Monopoly.Tests/            xUnit: Core, konfiguracja, integracja serwera (Kestrel w procesie), symulacja botów
```

**Zależności projektów:**
```
Core        <- (nic)
Contracts   <- (nic)
Server      -> Core, Contracts
Client      -> Core (tylko do rysowania planszy: Board, GameRules), Contracts
Tests       -> Core, Server, Contracts
```
Klient nie referuje Servera (to projekt ASP.NET). Dlatego DTO są w osobnym `Contracts`.

---

## 3. Monopoly.Core

Zasada: **wszystkie decyzje o legalności ruchu i wszystkie skutki ruchu są tutaj.** Niedozwolona akcja = `InvalidOperationException` z czytelnym komunikatem (angielskim); serwer opakowuje ją w komunikat po polsku dla gracza. Każda akcja zwraca listę zdarzeń (`IReadOnlyList<GameEvent>`).

### 3.1 Model (katalog główny)
| Plik | Rola |
|------|------|
| `Board.cs` | 40 pól (`Spaces`, indeksator, `Count`), `Layout` (`BoardLayout`), `GetPropertiesOfCountry(country)` |
| `GameState.cs` | Gracze, `CurrentPlayerIndex`, poziomy budynków (`Get/SetBuildingLevel`), `FindOwner(spaceIndex)`, `FindPlayer(id)`, `GetActivePlayers()`. Własność jest zapisana **u gracza** (`Player.OwnedSpaces`), nie na polu |
| `Player.cs` | `Cash`, `Position`, `GetOutOfJailCards`, `IsInJail`, `JailTurnsRemaining`, `IsBankrupt`, `OwnedSpaces` (Add/Remove) |
| `IDice.cs`, `SystemDice.cs` | Wstrzykiwany generator `Roll(sides)`; testy używają `FakeDice` (skrypt) lub `SystemDice(new Random(seed))` |

**Poziomy budynków:** 0 = brak, 1..`MaxHousesPerProperty` = domki, `MaxHousesPerProperty + 1` = hotel (`PropertyManager.MaxBuildingLevel`).

### 3.2 Pola: `Spaces/`
`Space` (abstrakcyjne: `Index`, `Name`, `TypeName`), `OwnableSpace` (`Price`) → `PropertySpace` (`Country`, `RentByOwnedProperties`, `RentByBuildings`, `BuildCost`), `RailroadSpace`, `UtilitySpace`; `StartSpace`, `JailSpace`, `FreeParkingSpace`, `GoToJailSpace`, `TaxSpace` (`Percent`), `ChanceSpace`, `PlaceholderSpace` (pola 7, 32, 37: "do ustalenia").
**Rozszerzalność:** każdy typ ma `[SpaceType("Nazwa")]`; `SpaceTypeRegistry.Default` znajduje je refleksją po assembly (`SpaceTypeNames` trzyma stałe nazw). Nowy typ pola = nowa klasa + wpis w `board.json`, bez zmian istniejącego kodu (ale skutek lądowania trzeba dopisać w `TurnEngine.HandleLanding`, patrz 11).

### 3.3 Silnik tury: `Turns/TurnEngine.cs` (~680 linii, serce gry)
- Konstruktor: `TurnEngine(GameState, IDice, GameRules, CardDeck? deck)`. Waliduje planszę z regułami (`GameSetupValidator`) i karty (`CardSetupValidator`).
- **Faza tury** (`TurnPhase`): `AwaitingRoll` (trzeba rzucić; po dublu znowu) → `AwaitingEndTurn` (można budować, sprzedawać, wymieniać, kończyć); `Auction` (licytacja, po niej wraca poprzednia faza).
- Akcje: `Roll()`, `PayJailFine()`, `UseGetOutOfJailCard()`, `BuyCurrentSpace()`, `DeclinePurchase()`, `Build(i)`, `SellBuilding(i)`, `SellProperty(i)`, `DeclareBankruptcy(playerId)` (w dowolnym momencie, także poza turą), `EndTurn()`.
- **Hipoteka**: `GameState.IsMortgaged/SetMortgaged/GetMortgagedSpaces`; `PropertyManager.Mortgage/Redeem/GetMortgageValue/GetRedeemCost`; `TurnEngine.Mortgage(i)` / `Redeem(i)` (tylko w swojej turze; zastaw liczy się jak ręczna sprzedaż, więc blokuje automatyczną); zdarzenia `PropertyMortgaged`, `PropertyRedeemed`, `RentWaived(Mortgaged)`; stan: `GameStateDto.MortgagedSpaces`, zapis: `GameSnapshot.MortgagedSpaces`; bankrut traci flagi.
- **Licytacja** (`AuctionsEnabled`, domyślnie false; serwer włącza z rules.json): `DeclinePurchase()` startuje `AuctionState`; `PlaceBid(playerId, kwota)` i `PassAuction(playerId)` mogą wysłać wszyscy aktywni gracze; koniec, gdy został jeden licytujący z ofertą (albo wszyscy spasowali); `ExpireAuction()` kończy po czasie (wygrywa najwyższa oferta). Przy włączonych licytacjach `Roll()` i `EndTurn()` są odmawiane, gdy czeka oferta zakupu.
- **Auto-koniec tury** (`AutoEndTurn`, domyślnie false): po rzucie / zakupie / licytacji tura kończy się sama, gdy nie ma oferty, aukcji, dodatkowego rzutu, gotówka ≥ 0 i (w turze wsadzenia do więzienia) gracz nie ma karty wyjścia. `ForceEndTurn()` = zegar tury: rozstrzyga aukcję, odrzuca ofertę (→ aukcja) i kończy turę.
- Stan prywatny: `_pendingPurchaseSpace`, `_doublesInRow`, `_jailedThisTurn` (karta wyjścia tylko w tej turze), `_soldThisTurn` (blokuje sprzedaż automatyczną), `_gameOver`, `_winner`. Zapis/odczyt: `CreateSnapshot()` / `RestoreSnapshot()` (`TurnEngineSnapshot`).
- Przebieg `Roll()`: kostki → (w więzieniu: `RollInJail`) → licznik dubli (trzeci = `SendToJail` na `JailTurnsFromTripleDouble`, bez ruchu) → `MoveBy` (premia Start gdy przejście lub stanięcie) → `HandleLanding` (Areszt, Podatek, Karta, pole do kupienia → `PurchaseOffered`, czynsz, zwolnienie z czynszu gdy właściciel w więzieniu) → dubel = `ExtraRollGranted`.
- `EndTurn()`: gdy gotówka < 0 i gracz nic nie sprzedał ręcznie → `AssetLiquidator` sprzedaje; gdy nadal < 0 i gracz nie ma nic → przegrywa (`BankruptcyReason.CouldNotCoverDebt`); potem następny aktywny gracz (`AdvanceToNextActivePlayer` zeruje stan tury). `CheckGameOver`: został jeden aktywny → `GameOver`.
- `Eliminate`: majątek, karty wyjścia (wracają do talii) i gotówka wracają do banku (**nie** do wierzyciela; TODO: ustalić).
- Czynsz może zepchnąć gotówkę poniżej 0 (świadomie; rozlicza to `EndTurn`).

### 3.4 Ekonomia: `Economy/`
- `PropertyManager`: `Buy`, `Build`, `SellBuilding`, `SellProperty` + sprawdzenia `GetBuildProblem`, `GetSellBuildingProblem`, `GetSellPropertyProblem` (zwracają tekst powodu albo `null`; używa ich symulacja botów). Budowa tylko przy komplecie kraju (`OwnsWholeCountry`). Sprzedaż pola odrzucona, gdy którekolwiek pole tego kraju ma budynki.
- `RentCalculator`: miejscowość (tabela po liczbie posiadanych w kraju lub po poziomie budynku), kolej (`RailroadRents` po liczbie kolei), media (`UtilityRent`: baza jedno/oba + dopłaty za miejscowości, domki, hotele właściciela; koleje i media się nie liczą).
- `TaxCalculator` (procent aktualnej gotówki, zaokrąglenie z `rules.json`), `SaleCalculator` (zwrot % ceny, w dół), `AssetLiquidator` (najpierw budynki: od najbardziej zabudowanego, potem pola od najtańszego; kończy gdy saldo ≥ 0).

### 3.5 Wymiana: `Trading/TradeService.cs`
`Propose`, `Counter`, `Accept`, `Reject`, `Cancel`, `GetProblems(offer)`. Oferta = `TradeOffer` (proponujący A daje `Offered`, cel B daje `Requested`) ze stroną `TradeSide` (gotówka, lista pól, liczba kart wyjścia). Walidacja przy proponowaniu **i** przy akceptacji; oferta, która stała się nieważna, jest anulowana (`TradeCancelled`/`NoLongerValid`), nic się nie przesuwa. Wykonanie jest atomowe (`Execute` z przywróceniem obu graczy przy wyjątku). Nie wolno handlować polami z kraju, w którym są budynki. Wymiana nie zmienia tury. Oferty nie są zapisywane na dysk (znikają po restarcie serwera).

### 3.6 Karty: `Cards/`
`CardDeck` (talia: `DrawPile`, `HeldCards`, `Draw`, `ReturnHeldCard`, `Shuffle` przez `IDice`, `RestoreOrder` do wczytania zapisu), `Card` (`Id`, `Text`, `Effect`), `CardEffect` + efekty z `[CardEffectType("...")]` odnajdywane refleksją w `CardEffectRegistry`: `GetOutOfJailFree` (karta trzymana przez gracza), `PayOtherPlayers`, `Reward`, `Penalty`, `MoveToSpace` (tylko do przodu, nie na pole Chance). `CardContext` daje efektowi stan, reguły, gracza i listę zdarzeń. Karta trzymana wypada z obiegu, aż gracz ją odda.

### 3.7 Konfiguracja i walidacja: `Config/`, `Validation/`
Loadery (`BoardLoader`, `GameRulesLoader`, `CardLoader`) wczytują JSON, wyjątki `*LoadException`. `BoardValidator` pilnuje specyfikacji planszy (40 pól, rogi, koleje na 5/15/25/35, boki 5/6/6/5, ceny ściśle rosnące, długości tabel czynszu). `GameSetupValidator` sprawdza zgodność planszy z regułami (np. liczba poziomów budynków).

### 3.8 Zdarzenia: `Events/`
Jedna klasa na zdarzenie, wspólna baza `GameEvent(PlayerId)`. Pełna lista: `TurnStarted`, `TurnEnded`, `DiceRolled`, `ExtraRollGranted`, `PlayerMoved`, `PassedStart`, `PurchaseOffered`, `PurchaseDeclined`, `PropertyPurchased`, `RentPaid`, `RentWaived`, `TaxPaid`, `BuildingBuilt`, `BuildingSold`, `PropertySold`, `CardDrawn`, `CardCashPaid`, `CardCashReceived`, `CardPaidToPlayers`, `JailCardReceived`, `JailCardUsed`, `SentToJail`, `JailTurnsServed`(`JailTurnServed`), `JailFinePaid`, `ReleasedFromJail`, `PlayerBankrupt`, `GameOver`, `TradeProposed`, `TradeAccepted`, `TradeRejected`, `TradeCancelled`. Serwer serializuje je refleksyjnie (nazwa klasy + właściwości w camelCase, enumy jako tekst), więc **nowe zdarzenie nie wymaga zmian w serwerze**, ale klient (`EventLogFormatter`) i symulacja (`WorldSnapshot.ApplyOne`, jeśli zdarzenie rusza pieniędzmi lub własnością) trzeba uzupełnić.

---

## 4. Config (`config/`)

| Plik | Zawartość |
|------|-----------|
| `board.json` | `layout` (`spaceCount`, `cornerIndices`, `railroadIndices`, `propertiesPerSide`), `spaces[]` z `index`, `type`, `name` i polami zależnymi od typu (`price`, `country`, `rentByOwnedProperties`, `rentByBuildings`, `buildCost`, `taxPercent`) |
| `rules.json` | `minPlayers`, `maxPlayers`, `startingCash`, `startBonus`, `jailFine`, `jailTurnsFromGoToJailSpace`, `jailTurnsFromTripleDouble`, `tripleDoubleLimit`, `diceSides`, `maxHousesPerProperty`, `railroadRents[]`, `taxRounding`, `utilityRent{oneOwned,bothOwned,perProperty,perHouse,perHotel}`, `sellRefundPercent` |
| `cards.json` | `cards[]` z `id`, `type`, `text` i parametrami efektu (`amount`, `targetSpace`). Aktualnie 12 kart |
| `client.json` | `serverUrl` (domyślny adres na ekranie startowym), `diceSound`, `stepSound`, `moveStepMilliseconds` (patrz `config/media/README.md`) |

Wszystkie wartości są tymczasowe ("status": "TODO: ustalić"). Wszystkie cztery pliki kopiują się do `bin/.../config` serwera, klienta i testów (`<None Include="..\config\*.json" Link=... CopyToOutputDirectory=...>`). Serwer czyta z `Monopoly:ConfigDirectory` albo z `config` obok programu.

**Plansza w skrócie:** 0 Start, 10 Więzienie (samo stanięcie nic nie robi), 20 Wakacje, 30 Areszt; koleje 5/15/25/35; media 12 i 28; podatek 9; karty 2/17/22/34; pola `Placeholder` 7/32/37; 22 miejscowości w 8 krajach (3,2,3,3,3,3,2,3), ceny 60..330.

---

## 5. Protokół (Monopoly.Contracts + `GameHub`)

**Tożsamość:** `POST /api/players` z `{name}` → `{playerId, name, token}` (token pokazany raz, w bazie tylko SHA-256). Połączenie z hubem `/game` z tokenem w nagłówku `Authorization: Bearer ...` albo w `access_token` (middleware w `ServerApp` zwraca 401 bez poprawnego tokenu).

**Komendy huba** (nazwy w `ContractNames`; odmowa = `HubException` z polskim komunikatem):
| Komenda | Kto może |
|---------|----------|
| `CreateRoom`, `JoinRoom(code)` | każdy gracz bez nieskończonego pokoju (`JoinRoom` na własny pokój po prostu odsyła stan) |
| `StartGame` | gospodarz, min. `minPlayers` osób |
| `RollDice`, `BuyProperty`, `DeclineBuy`, `BuildHouse(i)`, `SellHouse(i)`, `SellProperty(i)`, `MortgageProperty(i)`, `RedeemProperty(i)`, `PayJailFine`, `UseJailCard`, `EndTurn` | **tylko gracz, którego jest tura** (`TurnCommand`) |
| `SetAvatar(png)` (PNG do 256 KB; zdjęcie pionka, plik `avatars/{playerId}.png` obok bazy; stan niesie `MemberDto.AvatarHash`, plik: `GET /api/avatars/{playerId}`), `GetRoomConfig` (board/cards/rules jako tekst JSON), `SetRoomConfig(dto)` (tylko gospodarz, w lobby; serwer waliduje próbnym startem silnika; `RoomStateDto.ConfigVersion` > 0 = własna konfiguracja, zapisywana z pokojem, klient rysuje planszę z niej) | każdy gracz (`SetRoomConfig` tylko gospodarz) |
| `DeclareBankruptcy`, `Bid(kwota)`, `PassAuction` | każdy gracz w grze, w dowolnym momencie (`Bid`/`PassAuction` tylko podczas licytacji) |
| `ProposeTrade(targetId, offered, requested)` → `offerId`, `AcceptTrade`, `RejectTrade`, `CancelTrade` | każdy gracz w dowolnym momencie (`AnyTimeCommand`) |

**Odpowiedź:** po każdej udanej komendzie serwer wysyła `"Update"` (`RoomUpdateDto`) do całej grupy pokoju: `Command`, `RoomCode`, `Version` (rośnie przy każdej zmianie; aktualizacje obecności zachowują wersję), `Events[]` (`EventDto{Type, Data}`) i **pełny** `State` (`RoomStateDto`: status `Lobby|InProgress|Finished`, gospodarz, min/max graczy, `Members[]`, `Game` z `CurrentPlayerId`, `Phase`, `PendingPurchaseSpaceIndex`, `IsGameOver`, `WinnerId`, `Players[]`, `Buildings[]`, `OpenTrades[]`, `Auction` (`AuctionDto`), `TurnSecondsLeft`). Klient odlicza czas sam od otrzymanej liczby sekund. Klient niczego nie liczy, tylko rysuje ten stan.

**Połączenie/rozłączenie:** po `OnConnectedAsync` serwer dołącza połączenie do grupy pokoju gracza i wysyła aktualny stan (komenda `"Connected"`); po rozłączeniu `Member.Connected=false` (komenda `"Disconnected"`), gra toczy się dalej.

**Brak** w protokole: lista dozwolonych komend (klient zgaduje po stanie), komenda opuszczenia pokoju. Zmiana protokołu wymaga zgody użytkownika.

---

## 6. Monopoly.Server

| Plik | Rola |
|------|------|
| `Program.cs` | jedna linia: `ServerApp.Build(args).Run()` |
| `ServerApp.cs` | składanie aplikacji (DI, SQLite, migracje przy starcie, wczytanie zapisanych pokoi, middleware tokenu, `MapHub`, `POST /api/players`). `Build(args, configureServices)` pozwala testom podmienić usługi (np. `IDice`) |
| `ServerOptions.cs` | sekcja `Monopoly`: `ConfigDirectory`, `DatabasePath` (domyślnie `monopoly.db`) |
| `Hubs/GameHub.cs` | cienka warstwa: tożsamość z tokenu, mapowanie komend na `RoomService`, `HubException` przy odmowie, broadcast `Update` |
| `Services/RoomService.cs` | pokoje i komendy. **Jedna komenda naraz na pokój** (`Room.Gate`). Sprawdza *kto* może (członkostwo, gospodarz, tura), reguły zostawia Core (`InvalidOperationException` → `GameCommandException` "Niedozwolona komenda: ..."). Po każdej zmianie: `Version++`, zapis do SQLite, dopiero potem odpowiedź. Błędy zapisu są logowane, nie rzucane |
| `Services/TurnClockService.cs` | usługa tła, co sekundę `RoomService.TickAsync()`: kończy licytacje (`ExpireAuction`) i tury (`ForceEndTurn`) po czasie z `Room.AuctionDeadlineUtc` / `TurnDeadlineUtc` (zegar tury startuje z turą i przy każdym rzucie; nie są zapisywane, po restarcie dostają nowy czas) i rozsyła `Update` |
| `Services/PlayerService.cs` | tożsamość (nazwa 1-24 znaki, losowy token 32 B, hash SHA-256) |
| `Services/ConnectionRegistry.cs` | które połączenia ma gracz (gracz jest "połączony", gdy ma ≥ 1) |
| `Services/GameContent.cs` | `board`, `rules`, `cards` wczytane raz, współdzielone read-only |
| `Services/GameCommandException.cs` | odmowa z komunikatem dla gracza |
| `Game/Room.cs`, `RoomMember.cs`, `RoomStatus.cs` | pokój (kod, gospodarz, członkowie, `GameSession`, `Version`, `Gate`) |
| `Game/GameSession.cs` | sklejenie obiektów Core (`GameState`, `CardDeck`, `TurnEngine`, `TradeService`) + `StartNew` / `Restore` / `CreateSnapshot` |
| `Dto/StateMapper.cs` | Core → DTO (czyste kopiowanie, bez reguł), serializacja zdarzeń, `FromDto(TradeSideDto)` |
| `Persistence/` | `RoomStore` (zapis i odczyt nieskończonych pokoi), `RoomSerializer` (JSON), `Snapshots.cs` (DTO zapisu) |
| `Data/` | `MonopolyDbContext` (tabele `Players`, `Rooms`), `PlayerAccount`, `RoomRecord` (cały pokój jako jeden JSON), `Migrations/` (**pisane ręcznie**; `PendingModelChangesWarning` jest wyciszony w `ServerApp`) |

Po restarcie serwera nieskończone gry wracają z bazy (`LoadFromDatabaseAsync`); otwarte oferty wymiany znikają. Gracz może siedzieć tylko w jednym nieskończonym pokoju. Zmiana modelu bazy = ręczna migracja + aktualizacja `MonopolyDbContextModelSnapshot`.

---

## 7. Monopoly.Client (Avalonia 12, MVVM)

### 7.1 Start i przepływ
`Program.cs` → `App.axaml.cs`: czyta `config/client.json` (`ClientSettings`), `config/board.json` i `rules.json` (`GameConfiguration`, tylko do rysowania planszy i podpisów), składa `MainWindowViewModel` (z `SignalRGameServer`, `IdentityStore`, `AvaloniaUiScheduler`). Błąd konfiguracji = okno pokazuje tylko komunikat.

`MainWindowViewModel` (korzeń, implementuje `IGameHost`) trzyma `CurrentScreen`: `StartViewModel` → `LobbyViewModel` → `GameViewModel`; `MainWindow.axaml` wybiera widok po typie (`DataTemplate DataType=...`). Przepływ **Utwórz/Dołącz**: tożsamość z `IdentityStore` (klucz: serwer + nazwa gracza, plik w `%AppData%/Monopoly`; 401 → usuń i utwórz nową) → `ConnectAsync` → czeka do 1,5 s na stan z serwera (wznowienie trwającej gry; zakończona gra jest ignorowana) → jeśli brak: `CreateRoom` / `JoinRoom`. Każdy `Update` zamienia ekran według `Status` pokoju; wersje starsze niż ostatnia są pomijane.

Błędy komend: `IGameHost.TrySendAsync` łapie wyjątki, pokazuje komunikat w czerwonym pasku (`ErrorText`). Rozłączenie: żółty pasek + "Połącz ponownie"; SignalR sam próbuje się łączyć (`PatientRetryPolicy`: 0, 2, 5 s, potem co 10 s, do 40 prób).

### 7.2 Katalogi
- `Services/`: `IGameServer` (+ `SignalRGameServer`, `ServerRefusedException`), `IdentityStore`, `ClientSettings`, `GameConfiguration`, `IUiScheduler` (+ `AvaloniaUiScheduler`; wątek sieci → wątek UI), `ServerErrors` (wyjątek → komunikat po polsku), `ClientMedia` (dźwięki i grafika z `config/media`, patrz niżej), `ISoundPlayer` + `SystemSoundPlayer` (WAV przez `winmm.dll`, bez pakietu; poza Windows cisza).
- `ViewModels/`: `MainWindowViewModel`, `StartViewModel`, `LobbyViewModel`, `GameViewModel` (łączy resztę, dopisuje dziennik, animuje kości), `BoardViewModel` + `SpaceViewModel` (+ `BuildingMarker`), `PlayersPanelViewModel` + `PlayerViewModel`, `ActionsViewModel` (przyciski i ich dostępność), `TradeViewModel` (okno wymiany + lista WSZYSTKICH otwartych wymian `OpenTrades`; `SelectableSpace`, `PlayerChoice`, `TradeOfferViewModel` = jeden wiersz listy z dwuetapowym akceptowaniem), `DiceViewModel`, `EventLogFormatter` (zdarzenie → linia po polsku, `DescribeSide`), `OwnedSpaceItem`, `Palettes`, `PolishText` (`Money`, `Plural`), `IGameHost`.
- `Views/` (AXAML + minimalny code-behind): `MainWindow`, `StartView`, `LobbyView`, `GameView` (plansza, gracze, akcje, dziennik, nakładki: wymiana, oferty przychodzące, potwierdzenie bankructwa, koniec gry), `BoardView`, `SpaceView`, `PlayersPanelView`, `ActionsView`, `TradeWindowView`, `IncomingOffersView` (nazwa historyczna: to lista otwartych wymian w lewym menu).
- `Controls/`: `BoardMetrics` (stałe geometrii: rozmiar rogu 140, szerokość pola 100, plansza 1180), `BoardPanel` (własny panel układający pole `i` na obwodzie planszy; `Viewbox` skaluje całość, bez przewijania).

### 7.3 Zasady przy zmianach w kliencie
- **Compiled bindings są włączone** (`AvaloniaUseCompiledBindingsByDefault`): każdy widok i każdy `DataTemplate` ma `x:DataType`. Nie ustawiaj `DataContext="{Binding X}"` na elemencie z własnym `x:DataType`; wzorzec w repo: wewnętrzny widok dostaje `DataContext="{Binding X}"`, a `IsVisible` bierze się z opakowującego `Panel`, który wiąże się przez ścieżkę (np. `Trade.IsOpen`). `TextBox` z właściwością o prywatnym `set` → `Mode=OneWay`.
- Brak generatorów źródeł `[ObservableProperty]`: właściwości pisane ręcznie przez `SetProperty`. Komendy: `AsyncRelayCommand`/`RelayCommand`. **Używaj lambd `() => ...`, nie `delegate { ... }`**, bo `delegate { }` jest niejednoznaczne między `Func<Task>` a `Func<CancellationToken, Task>` w konstruktorze `AsyncRelayCommand`.
- Dostępność przycisków (`ActionsViewModel.Apply`) wynika z prostych flag stanu (czyja tura, faza, oczekujący zakup, więzienie, karta). To tylko podpowiedź; decyduje serwer, a jego odmowa pojawia się w pasku błędu. Przyszłe ulepszenie: pole `AllowedCommands` w `RoomStateDto` (zmiana protokołu, wymaga zgody).
- Animacja kości jest tylko dekoracją (`DiceViewModel.PlayAsync`); wynik zawsze z `DiceRolled`. Dziennik pomija zdarzenia z wersji już widzianej (aktualizacje obecności).
- Motyw wymuszony jasny (`RequestedThemeVariant="Light"`), napisy czarne (system z ciemnym motywem dawał nieczytelne jasne napisy).
- Wybór pola do budowy/sprzedaży odbywa się z listy "Moje posiadłości", nie przez kliknięcie planszy.
- **Układ ekranu gry** (`GameView`): lewa kolumna 300 px = kod pokoju, gracze, dziennik (wpisy z kolorową ikoną gracza: `LogEntryViewModel`); środek = plansza (w środku: dwa pojemniki na karty `CardSlotViewModel`, napis, kostki); prawa kolumna 340 px = `ActionsView` (komunikat, lista otwartych wymian, "Wymiana...", w jednym rzędzie "Zakończ turę" (lewy dolny róg tej kolumny) i "Rzuć kością"). Decyzje to okna wyskakujące w `GameView`: kupno pola (`Actions.IsPurchasePromptVisible`), więzienie (karta tuż po trafieniu: `IsJailCardPromptVisible`, wykup i rzut: `IsJailFinePromptVisible`; "Nie teraz" ukrywa okno do zmiany stanu).
- **Okno miejscowości** (`SpaceDetailsViewModel` + `SpaceDetailsView`): otwiera się kliknięciem pola na planszy (`SpaceView` → `SpaceViewModel.Open` → `BoardViewModel` → `GameViewModel.OpenSpace`). Pokazuje czynsze z `board.json`/`rules.json`, koszt budowy i cenę sprzedaży do banku (`sellRefundPercent`), a dla własnego pola przyciski: kup domek, sprzedaj domek, sprzedaj do banku. Budowa jest zablokowana (z podpowiedzią), dopóki gracz nie ma wszystkich miejscowości kraju; to tylko podpowiedź, serwer i tak sprawdza. Zastępuje listę "Moje posiadłości" z menu (`OwnedSpaceItem.cs` został w projekcie, ale nie jest używany).
- Rozmiary planszy: `BoardMetrics` (róg 170, pole 112); czcionki i pionki w `SpaceView.axaml` są duże, bo `Viewbox` skaluje całość do okna.
- **Wymiana:** okno najpierw pokazuje tylko wybór gracza (`HasPartner`); po wyborze pojawiają się obie strony (gotówka, karty wyjścia, posiadłości z nazwą kraju). Nie ma limitu poza tym, co gracz faktycznie ma (serwer sprawdza); wymiana "0 zł za 5 miejscowości" jest dozwolona. Oferta do mnie: "Akceptuj" pokazuje dopiero "Potwierdź wymianę" / "Wróć"; stan potwierdzania jest pamiętany w `TradeViewModel._confirmingOfferId` między aktualizacjami.
- **Ruch pionków krok po kroku:** `GameViewModel.QueuePawnSteps` zamienia zdarzenia `PlayerMoved` (pole po polu) i `SentToJail` (skok) na kolejkę kroków; `RunPawnStepsAsync` odtwarza je co `moveStepMilliseconds` (domyślnie 500 ms, `client.json`), z dźwiękiem kroku. `BoardViewModel.SetPawnOverride` pokazuje pionek w pośrednim miejscu, a po zakończeniu `ClearPawnOverrides` wraca do stanu z serwera. Pierwszy krok po rzucie czeka na koniec animacji kostek. W trakcie ruchu przyciski tury są wyłączone (`ActionsViewModel.SetBusy`). Tylko prezentacja: stan gry jest od razu prawdziwy.
- **Media** (`config/media/`, opisane w README tamże): `diceSound`, `stepSound` (WAV) i `moveStepMilliseconds` w `config/client.json`. Brak pliku = brak dźwięku. MP3 wymaga nowego pakietu NuGet (zgoda użytkownika).

---

## 8. Monopoly.Tests

Uruchamianie: `dotnet test`. Konfiguracja trafia obok testów (`bin/Debug/net10.0/config`), ścieżki w `Helpers/TestBoards.cs`.

| Obszar | Pliki |
|--------|-------|
| Plansza i konfiguracja | `BoardLoaderTests`, `BoardValidatorTests`, `GameRulesLoaderTests`, `ConfigConsistencyTests`, `SpaceTypeRegistryTests`, `PlayerAndGameStateTests` |
| Silnik tury | `TurnEngineMovementTests`, `TurnEngineJailTests`, `PurchaseTests`, `BuildingTests`, `RentTests`, `TaxTests`, `SalesAndBankruptcyTests` (sprzedaż, auto-sprzedaż, bankructwo, koniec gry) |
| Karty | `CardLoaderTests`, `CardDeckTests`, `CardEffectTests` |
| Wymiana | `TradeTests` |
| Wsparcie serwera w Core | `CoreServerSupportTests` (snapshoty, `DeclinePurchase`, limity graczy) |
| Serwer | `ServerIntegrationTests` (prawdziwy Kestrel w procesie przez `ServerTestHost`, klienci `HubTestClient`; dwóch klientów, wznowienie po restarcie, odmowy, wymiana) |
| Symulacja | `SimulationTests` + `Simulation/` (`SimulatedGame`, `SimulationRunner`, `InvariantChecker`, `WorldSnapshot`, `SimulationResult`), `InvariantCheckerTests` |
| Regresje | `SpecComplianceRegressionTests` |

**Helpery:** `TurnTestContext.Create(n)` (prawdziwy `board.json`/`rules.json`, gracze `p1..pN`, `FakeDice`; `Roll(d1,d2)`, `Give(player, spaces...)`, `PutInJail`, `PlayFillerTurn`), `FakeDice` (skrypt kości), `CardTestContext`, `ServerTestHost`, `HubTestClient` (`SendAsync` czeka na kolejny `Update`; `WaitForAsync(warunek)`). W testach indeksy pól pochodzą z `config/board.json` (np. Kraj 1 = 1,3,4; kolej 5; media 12, 28).

**Symulacja:** 4 boty wybierają losowo spośród *legalnych* akcji (pytają `PropertyManager.Get*Problem` i `TradeService.GetProblems`). Po każdej akcji `WorldSnapshot` porównuje rzeczywisty stan z tym, co wynika ze zdarzeń (gotówka, pozycje, własność, poziomy budynków, karty wyjścia), a `InvariantChecker` sprawdza niezmienniki (jeden właściciel, domki tylko przy komplecie kraju, spójne więzienie, liczba kart, koniec gry). Pierwsze naruszenie zatrzymuje partię; seed ją odtwarza. Raport: `bin/Debug/net10.0/simulation-report.txt`. `MONOPOLY_SIM_GAMES` zmienia liczbę partii (domyślnie 1000). Nowe zdarzenie ruszające pieniędzmi lub własnością trzeba dopisać w `WorldSnapshot.ApplyOne`, inaczej symulacja zgłosi niezgodność.

**Brak** testów jednostkowych klienta (ViewModeli).

---

## 9. Specyfikacja → kod

| Pkt | Gdzie |
|-----|-------|
| 1 Plansza | `config/board.json`, `Validation/BoardValidator`, `Board`, układ graficzny `Controls/BoardPanel` |
| 2 Miejscowości, ceny | `board.json`, `BoardValidator`, `Spaces/PropertySpace` |
| 3 Domki, hotele | `Economy/PropertyManager` (`GetBuildProblem`, `GetSellPropertyProblem`), `GameState.Get/SetBuildingLevel` |
| 4 Czynsz | `Economy/RentCalculator`, tabele w `board.json`, `railroadRents` i `utilityRent` w `rules.json` |
| 5 Pola specjalne | `TurnEngine.HandleLanding`, `Spaces/*`, `Economy/TaxCalculator`, `Cards/*` |
| 6 Ruch | `TurnEngine.Roll` / `MoveBy` |
| 7 Więzienie | `TurnEngine` (`SendToJail`, `RollInJail`, `PayJailFine`, `UseGetOutOfJailCard`, `Release`), `ResolveOwnableSpace` (brak czynszu od uwięzionego) |
| 8 Porażka | `TurnEngine.EndTurn`, `Economy/AssetLiquidator`, `DeclareBankruptcy`, `Eliminate` |
| 9 Koniec gry | `TurnEngine.CheckGameOver`, zdarzenie `GameOver` |
| 10 Wymiana | `Trading/TradeService`; serwer: `GameHub.ProposeTrade/Accept/Reject/Cancel`; klient: `TradeViewModel` |
| 11 Config zamiast kodu | `config/*.json` + loadery; w kodzie brak liczb gry |

---

## 10. Konwencje kodu i znane pułapki

- C# prosty: jawne `using` (ImplicitUsings wyłączone), `Nullable` włączone, brak egzotycznych konstrukcji; klasy z jedną odpowiedzialnością, komentarze `///` po angielsku, komunikaty dla gracza po polsku.
- Zmienna lokalna o nazwie `board` obok typu `Monopoly.Core.Board` bywa mylona; używaj `Board board`/`_board` świadomie.
- `SignalR RetryContext.PreviousRetryCount` to `long` (rzutuj na `int`).
- `Context.Items` w hubie: używaj `TryGetValue` (indeksator rzuca `KeyNotFoundException`).
- Pliki JSON wpisywane w testach (`ConfigConsistencyTests`, `GameRulesLoaderTests`...) zawierają własne kopie reguł: dodając pole wymagane w `rules.json`, zaktualizuj też te inline'owe JSON-y (raz zepsuło to testy: brak `minPlayers`/`maxPlayers`).
- Testy integracyjne serwera muszą czekać na `Update` odbiorcy, zanim odczytają jego stan (wyścig: wiadomość dociera asynchronicznie).
- Migracje EF są pisane ręcznie; nie ma narzędzia `dotnet ef` w sesji.
- Pliki usunięte w nowej wersji nie znikają u użytkownika po skopiowaniu zipa (patrz sekcja 1).

---

## 11. Jak dodać...

**Nowy typ pola:** klasa w `Core/Spaces` z `[SpaceType("Nazwa")]` (i stała w `SpaceTypeNames`), wpis w `board.json`, gałąź w `TurnEngine.HandleLanding`, w razie potrzeby nowe zdarzenie, test w `Tests`, obsługa w kliencie (`SpaceViewModel.DetermineKind`, `SpaceView.axaml`), zdarzenie w `EventLogFormatter`. Zamień pole `Placeholder` (7, 32, 37) na nowy typ.

**Nowy efekt karty:** klasa dziedzicząca `CardEffect` z `[CardEffectType("Nazwa")]` i konstruktorem `(CardData)`, stała w `CardEffectNames`, wpis w `cards.json`, test w `CardEffectTests`. Efekt musi zgłaszać każdą zmianę gotówki zdarzeniem (inaczej symulacja zgłosi niezgodność).

**Nowa reguła:** najpierw zapytaj użytkownika, jeśli zmienia obowiązującą regułę. Potem Core (+ wartości w `config/`), test, wpis w `docs/SPEC_COMPLIANCE.md`, a symulacja i `InvariantChecker` dostają ewentualny nowy niezmiennik.

**Nowa komenda sieciowa:** stała w `ContractNames`, metoda w `GameHub` (`TurnCommand` lub `AnyTimeCommand`), wywołanie metody Core, test w `ServerIntegrationTests`, obsługa w `ActionsViewModel`/`GameViewModel`. Zmiana istniejącego protokołu: zgoda użytkownika.

**Nowe zdarzenie:** klasa w `Core/Events`, wywołanie w Core, linia w `EventLogFormatter.Format`, wpis w `WorldSnapshot.ApplyOne` (jeśli rusza pieniędzmi, własnością, kartami lub pozycją), test.

**Nowe pole konfiguracyjne:** `GameRules` + `GameRulesLoader` (walidacja), `rules.json`, inline JSON-y w testach, `docs/OPEN_QUESTIONS.md`.

---

## 12. Stan i otwarte sprawy

Zrobione: etapy 0-10 (patrz niżej). Nic nie było kompilowane w sesji Claude'a; użytkownik potwierdził lokalnie build, 343 z 344 testów (po poprawce wyścigu w teście integracyjnym) i zbudowanie klienta. **Nie potwierdzono jeszcze lokalnie**: wyników symulacji 1000 partii oraz pełnej partii dwóch klientów (warunek "gotowe" Promptu 9).

**Do decyzji użytkownika:**
- Punkt 8: czy zostawić dosłowne "nic nie zrobił" (A), czy zawsze sprzedawać automatycznie na koniec tury przy ujemnym saldzie (B). Szczegóły w `docs/SPEC_COMPLIANCE.md`.
- Wszystkie wartości w `config/` są tymczasowe (ceny, czynsze, kwoty, karty, waluta w `PolishText`).
- `docs/OPEN_QUESTIONS.md`: m.in. dokąd trafia majątek bankruta (obecnie do banku), licytacja, limity i ważność ofert wymiany, układ dodatkowych pól (7, 32, 37).

**Znane ograniczenia:** brak komendy opuszczenia pokoju (klient tylko się rozłącza); oferty wymiany nie przeżywają restartu serwera; brak listy dozwolonych komend w stanie (przyciski zgadują); sprzedaż domków i pól jest dozwolona tylko w swojej turze (komendy tury); brak testów ViewModeli; brak haseł (tożsamość = nazwa + token).

**Pomysły na dalsze etapy:** `AllowedCommands` w stanie, komenda `LeaveRoom`, kliknięcie pola na planszy zamiast listy, dźwięki i lepsze animacje pionków, nowe pola specjalne, licytacja, testy ViewModeli, instalator/publikacja klienta.

---

## 13. Historia etapów (prompty)

| # | Zakres |
|---|--------|
| 0 | szkielet rozwiązania, `CLAUDE.md`, `config/`, `docs/` |
| 1 | model Core (pola, `Board`, `Player`, `GameState`), loader i walidator planszy |
| 2 | `GameRules`, `SystemDice`, zdarzenia, `TurnEngine` (ruch, dublet, więzienie) |
| 3 | zakup, budowa, czynsz, podatek (`PropertyManager`, `RentCalculator`, `TaxCalculator`) |
| 4 | sprzedaż, automatyczna sprzedaż, bankructwo, koniec gry (`AssetLiquidator`) |
| 5 | karty (`cards.json`, talia, efekty) |
| 6 | wymiana (`TradeService`) |
| 7 | serwer: EF Core SQLite, tożsamość, pokoje, hub SignalR, zapis i wznowienie, testy integracyjne |
| 8 | klient: widok planszy i panel graczy (na danych przykładowych) |
| 9 | klient: połączenie z serwerem i pełna rozgrywka (+ projekt `Monopoly.Contracts`) |
| 10 | symulacja botów, inwarianty, raport zgodności, dwie poprawki w Core |
| 11 | klient: nowe menu, pionki krok po kroku, dźwięki, wymiana wg nowego przepływu, lista otwartych wymian |
| 12 | klient: zamiana kolumn, okna decyzji, okno miejscowości, suwaki, dziennik z ikonami, większa plansza, pojemniki na karty; sprzedaż do banku 70% |

## Dwie talie kart (Szansa i Fundusz)

- `Card.DeckName` i `ChanceSpace.DeckName` pochodzą z pola `"deck"` w cards.json / board.json (brak = `"chance"`; znane: `chance`, `fund`; stałe w `DeckNames`). Pola Fundusz to zwykłe pola typu `Chance` z `"deck": "fund"` (indeksy 7, 32, 37).
- `TurnEngine` ma opcjonalną drugą talię (konstruktor z `fundDeck`); stare konstruktory działają jak dawniej. Pole losuje z talii wskazanej przez swoje `DeckName`; brak talii = nic się nie dzieje. Zatrzymana karta wyjścia z więzienia wraca do swojej talii (najpierw sprawdzana jest Szansa, potem Fundusz).
- `CardDrawn` niesie `deck`; klient pokazuje kartę w lewym (chance) lub prawym (fund) kontenerze. `CardSetupValidator` odrzuca nieznane nazwy talii.
- Zapis gry: `GameSnapshot.FundPile/FundHeld` (puste w starych zapisach = talia w kolejności z pliku). Serwer buduje obie talie z `GameContent.CardsOfDeck`.

## Wyjście z pokoju (LeaveRoom)

- Komenda huba `LeaveRoom` (`ContractNames.LeaveRoom`, `RoomService.LeaveRoomAsync`). Lobby: gracz znika z listy; gospodarz przechodzi na pierwszego z pozostałych; ostatni wychodzący zamyka pokój (status Finished, usunięty z pamięci, nie wczyta się po restarcie). Gra w toku: wyjście = bankructwo (`DeclareBankruptcy`), gra toczy się dalej albo kończy, gdy został jeden gracz. Po zakończonej grze wyjście tylko odpina gracza.
- Po wyjściu gracz może założyć lub dołączyć do innego pokoju, a ponowne połączenie nie odsyła mu już stanu starego pokoju. Zwykłe rozłączenie (zamknięcie okna, utrata sieci) nadal NIE usuwa gracza z pokoju.
- Klient: przyciski "Wyjdź do menu" / "Wyjdź z gry" / "Wróć do menu" wysyłają `LeaveRoom` (błąd ignorowany), a potem rozłączają się.

## Dozwolone komendy z serwera (AllowedCommands)

- `TurnEngine.GetAvailableActions()` (Core, enum `TurnAction`) mówi, co gracz na turze może zrobić teraz: rzut, kupno, odmowa, kara więzienna (tylko gdy stać), karta wyjścia (tylko w turze wsadzenia), koniec tury. Puste przy końcu gry i w trakcie licytacji.
- Serwer mapuje to na nazwy z `ContractNames` w `GameStateDto.AllowedCommands`; klient (`ActionsViewModel.CanDo`) tylko pokazuje/ukrywa przyciski według tej listy (plus warunek "to moja tura" i "pionek nie idzie"). Licytacja, bankructwo i handel nadal są liczone po stronie klienta jako "zawsze dozwolone dla żywego gracza".

## Nieobecni gracze (disconnectedGraceSeconds)

- `RoomService.TickAsync` zapamiętuje w `Room.DisconnectedSinceUtc` od kiedy każdy gracz trwającej gry jest rozłączony (nie jest zapisywane). Gdy gracz na turze jest nieobecny dłużej niż `rules.disconnectedGraceSeconds`, serwer wywołuje `ForceEndTurn` (komenda "AbsentSkipTurn"); w licytacji nieobecny uczestnik (poza liderem) dostaje `PassAuction` ("AbsentPassAuction"). 0 = wyłączone; testy domyślnie mają 0.
- Powrót gracza (połączenie) kasuje wpis, więc od razu znów decyduje sam. Zwykłe zegary (90 s tury, 10 s licytacji) działają dalej.


## Zdjęcie pionka z ekranu startowego

- `StartView` ma przycisk wyboru zdjęcia (ten sam `AvatarImage.ToPngBytes` co w lobby). Wybrany PNG trzyma `StartViewModel.PendingAvatar` (z podglądem), a `MainWindowViewModel.SendChosenAvatarAsync` wysyła go komendą `SetAvatar` zaraz po połączeniu, przed założeniem/dołączeniem do pokoju. Błąd wysyłki jest ignorowany (zdjęcie można ustawić w lobby). Serwer przechowuje zdjęcie per gracz, więc przy powrocie z tą samą nazwą nie trzeba go wybierać ponownie. Bez zmian protokołu.

## Przywracanie domyślnych ustawień pokoju (ResetRoomConfig)

- Komenda huba `ResetRoomConfig` (`RoomService.ResetRoomConfigAsync`): tylko gospodarz, tylko w lobby; kasuje `Room.CustomConfig/CustomContent` i podnosi `ConfigVersion` (klient dalej pobiera ustawienia pokoju przez `GetRoomConfig`, które zwraca teraz domyślne teksty serwera). W edytorze ustawień w lobby jest przycisk "Przywróć domyślne".

## Tabela zasad w edytorze ustawień

- Pierwsza zakładka okna ustawień (`LobbyViewModel.RuleRows`, `RuleRowViewModel`) pokazuje proste pola rules.json (liczby, przełączniki tak/nie, krótkie teksty; bez pól zaczynających się od `_` i `status`) z polskimi opisami. Edycja wiersza zmienia tekst `RulesJson` (przepisany z wcięciami), a zmiana tekstu w zakładce JSON przebudowuje tabelę. Listy i zagnieżdżone obiekty (np. `railroadRents`, `utilityRent`) edytuje się nadal w zakładce JSON. Tylko klient, bez zmian protokołu; serwer waliduje całość przy zapisie jak dotąd.

## Zmiany z 2026-11-05

- **Ceny w ustawieniach pokoju:** zasada "ceny rosną wraz z numerem pola" (spec pkt 2) dotyczy tylko domyślnej planszy z plików. `BoardLoader.LoadFromJson(json, false)` / `BoardValidator.Validate(board, false)` pomijają ją przy ustawieniach pokoju (serwer: `GameContent.FromJson`, klient: `GameConfiguration.FromJson`); reszta walidacji zostaje.
- **Zegar tury:** `PlayersPanelViewModel.ApplyTurnClock` pokazuje czas przy graczu na turze (kolor: dla niego zielony, od 10 s czerwony; dla pozostałych czarny, od 10 s czerwony); zegar na górze okna widzi tylko gracz z turą. Kolory: `TurnClockStyle`.
- **Automatyczna sprzedaż (pkt 8, wariant B):** na koniec tury przy ujemnym saldzie zawsze sprzedaż automatyczna (domki/hotele, potem posiadłości od najtańszej, bez zastawiania), niezależnie od ręcznych sprzedaży w tej turze.
- **Wyrzucenie nieobecnego:** `rules.disconnectedEliminationSeconds` (180 s): rozłączony tak długo gracz przegrywa (bankructwo). Gdy w pokoju nikt nie jest połączony (np. po restarcie serwera), liczniki nieobecności się nie biegną.
- **Testy ViewModeli:** `Monopoly.Tests/Client/ClientViewModelTests.cs`; projekt testów odwołuje się do `Monopoly.Client`. Testy nie tworzą pędzli ani bitmap Avalonia (brak platformy), więc obejmują tylko logikę bez grafiki: kolory zegara jako teksty, teksty, rozmiary pionków, tabela zasad.

## Tabele planszy i kart w edytorze ustawień

- `ConfigTables` (bez typów UI) czyta board.json (`spaces`) i cards.json (`cards`) do wierszy `ConfigRowViewModel` z polami `ConfigCellViewModel` (nazwa, kraj, cena, cena domku, podatek %, czynsze jako lista liczb po przecinku; treść karty, kwota, pole docelowe, talia) i zapisuje zmianę jednego pola z powrotem do tekstu JSON (`ApplyEdit`; zły numer = zmiana ignorowana, reszta pliku zostaje). `LobbyViewModel` przebudowuje tabele przy zmianie tekstu z zewnątrz, ale nie w trakcie edycji komórki. Pozostałe pola (typy pól, układ `layout`, indeksy) edytuje się w zakładkach JSON.
