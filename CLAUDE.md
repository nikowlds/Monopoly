# Monopoly (multiplayer, tury) — CLAUDE.md

Gra Monopoly na desktop: serwer autorytatywny (ASP.NET Core + SignalR + SQLite/EF Core), klient Avalonia UI (MVVM), czysta logika w Monopoly.Core.
Platforma: net10.0. Kod i nazwy po angielsku, teksty widoczne dla gracza po polsku.

## Struktura rozwiązania
- `Monopoly.Core` — czysta logika gry. Zero zależności od UI, sieci i bazy. Wstrzykiwany generator losowy `IDice` (testy deterministyczne).
- `Monopoly.Server` — ASP.NET Core + SignalR + SQLite (EF Core). Serwer jest autorytatywny.
- `Monopoly.Client` — Avalonia UI, MVVM (CommunityToolkit.Mvvm), polskie teksty interfejsu.
- `Monopoly.Tests` — xUnit, testy Core.
- `config/` — `board.json`, `cards.json`, `rules.json` (wartości tymczasowe, oznaczone "TODO: ustalić").
- `docs/OPEN_QUESTIONS.md` — lista rzeczy do ustalenia.

## SPECYFIKACJA ZASAD

1. PLANSZA: 40 pól w kwadracie, indeksy 0-39 zgodnie z ruchem wskazówek zegara. Rogi: 0 Start (lewy górny), 10 Więzienie (prawy górny; samo stanięcie NIE wsadza do więzienia), 20 Wakacje (prawy dolny; nic się nie dzieje), 30 Areszt (lewy dolny; wsadza do więzienia na 2 tury). Każdy bok ma 9 pól pośrednich. W środku każdego boku jest pole kolejowe: 5 Kolej Północ, 15 Kolej Wschód, 25 Kolej Południe, 35 Kolej Zachód.
2. MIEJSCOWOŚCI: 22 sztuki. Na bokach po kolei: 5, 6, 6, 5. Pogrupowane w kraje (rozmiary grup do ustalenia, konfigurowalne). Ceny rosną ściśle od pola 1 do 39; z dwóch sąsiednich pól to bliższe Startu jest zawsze tańsze.
3. DOMKI: gracz może budować domki dopiero, gdy ma wszystkie miejscowości danego kraju. Są też hotele (najwyższy poziom zabudowy).
4. CZYNSZ: rośnie z liczbą posiadanych miejscowości tego samego kraju oraz z liczbą domków i hoteli. (Ustalone później: gdy gracz ma cały kraj, czynsz każdej miejscowości tego kraju się podwaja; domki to 10×, 15×, 20×, 25×, hotel 50× czynszu bez domku; hotel kosztuje 3× domek. Wartości w config/.) Kolej: im więcej kolei ma właściciel, tym wyższy czynsz. Elektrownia i wodociąg: mają taką samą kwotę za stanięcie; gdy właściciel ma oba, kwota rośnie; dodatkowo rośnie z liczbą miejscowości, domków i hoteli właściciela (tylko tych).
5. POLA SPECJALNE: Start (przejście lub stanięcie daje kwotę z konfiguracji), Podatek (odejmuje 10% aktualnej gotówki gracza), Karta ze znakiem zapytania (patrz cards.json: karta wyjścia z więzienia, zapłata innym graczom, nagroda za wygrane zawody itp.). Kolejne pola specjalne będą dodawane w trakcie prac, więc typy pól mają być rozszerzalne.
6. RUCH: dwie kostki, ruch o sumę oczek. Dubel: gracz rusza się i rzuca ponownie w tej samej turze. Trzeci dubel z rzędu: gracz idzie do więzienia na 3 tury (bez ruchu).
7. WIĘZIENIE: gracz ze stanięcia na Areszcie siedzi 2 tury, po 3 dublach 3 tury. Wyjście: (a) karta wyjścia z więzienia, wyłącznie w tej samej turze, w której gracz trafił do więzienia, to jedyny sposób na natychmiastowe wyjście; (b) wyrzucenie dubla w więzieniu; (c) przeczekanie tur; (d) zapłacenie kwoty z konfiguracji. Gdy inny gracz stanie na polu uwięzionego, ten NIE pobiera od niego czynszu.
8. PORAŻKA: gracz przegrywa, gdy nie jest w stanie zapłacić należności i jego gotówka jest na minusie. Przed porażką może sam sprzedawać majątek. Jeśli na koniec swojej tury ma nadal ujemną gotówkę (niezależnie od tego, co zrobił ręcznie), gra sprzedaje automatycznie (bez zastawiania): najpierw domki/hotele, potem posiadłości od najmniej wartej do najbardziej wartej, aż saldo będzie >= 0. Jeśli po sprzedaży wszystkiego saldo nadal jest ujemne, gracz przegrywa. Dodatkowo istnieje przycisk bankructwa: natychmiast powoduje przegraną gracza.
9. KONIEC GRY: gdy w grze zostaje jeden gracz, on wygrywa.
10. WYMIANA: gracze mogą się wymieniać wszystkim: gotówką, miejscowościami (i innymi posiadłościami), kartami wyjścia z więzienia. Obie strony muszą zaakceptować. Wymiana jest atomowa i walidowana przez serwer.
11. ZASADA OGÓLNA: wszystko, co niejasne lub zmienne (ceny, czynsze, kwoty, układ dodatkowych pól), idzie do config/ jako wartość tymczasowa i do docs/OPEN_QUESTIONS.md. Nie wymyślaj wartości na stałe w kodzie.

12. HIPOTEKA (dodane później, wartości w config/rules.json): zastaw wypłaca mortgagePercent % ceny; wykup kosztuje wartość zastawu + mortgageInterestPercent %; zastawiona posiadłość nie daje czynszu i nie można jej wymieniać; nie wolno zastawiać, gdy w kraju są domki, ani budować, gdy coś w kraju jest zastawione; sprzedaż zastawionej płaci cenę sprzedaży minus wartość zastawu.

## TECHNOLOGIE
.NET, ASP.NET Core SignalR (komunikacja), Avalonia UI (klient), SQLite przez EF Core (konta, zapisy gier). Visual Studio Community lub VS Code.

## Konwencje
- Core nie zna UI ani sieci.
- Każda reguła ma test.
- Wartości liczbowe tylko w `config/`, nie w kodzie.
- Kod pisany bez kompilatora ma być prosty, z jawnymi `using` i bez egzotycznych funkcji języka.
- Każdy etap kończy się spakowaniem projektu do `monopoly.zip` (bez `bin/` i `obj/`).
- Dozwolone pakiety NuGet: SignalR client, Avalonia, CommunityToolkit.Mvvm, EF Core SQLite, xUnit. Każda inna zależność wymaga zgody.
- Nowy typ pola planszy = nowa klasa z atrybutem `[SpaceType("...")]`, bez zmian w istniejącym kodzie.

## Dokumentacja i stan prac
- Zacznij od `docs/ARCHITECTURE.md`: mapa plików, przepływy, konwencje, pułapki i lista rzeczy do zrobienia. Zgodność ze specyfikacją: `docs/SPEC_COMPLIANCE.md`. Otwarte pytania: `docs/OPEN_QUESTIONS.md`.
- Środowisko sesji nie ma .NET SDK: nie uruchamiaj `dotnet`; po zmianach zrób przegląd statyczny, spakuj `monopoly.zip` i poproś użytkownika o wynik `dotnet build` / `dotnet test`.
- Projekt `Monopoly.Contracts` (DTO i nazwy protokołu) jest współdzielony przez serwer i klienta. Zmiana protokołu huba wymaga zgody użytkownika.
- Przy usuwaniu lub przenoszeniu plików napisz użytkownikowi, które stare pliki ma skasować ręcznie (kopiowanie zipa ich nie usuwa).
- Gra przez sieć (Tailscale, uruchamianie serwera na `0.0.0.0`): `docs/NETWORK_PLAY.md`.
