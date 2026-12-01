# Do ustalenia (OPEN QUESTIONS)

Wszystkie wartości w `config/` są tymczasowe ("TODO: ustalić").

## Plansza
- [ ] Docelowy układ 40 pól: nazwy miejscowości, podział na kraje (rozmiary grup 2-3 są tymczasowe), pozycje pól Karta (?), Podatek, Placeholder.
- [ ] Ceny wszystkich pól (tymczasowo rosną co 10 od 60).
- [ ] Czy "ceny rosną ściśle od pola 1 do 39" dotyczy wszystkich pól kupowalnych (miejscowości, koleje, elektrownia, wodociąg), czy tylko miejscowości? Walidator sprawdza teraz WSZYSTKIE pola kupowalne.
- [ ] Co docelowo zastąpi pola Placeholder.
- [ ] Nazwy rogów, kolei i pól specjalnych (teksty po polsku).

## Czynsze i zabudowa
- [ ] Tabele czynszów miejscowości (bez domków, z domkami, hotel).
- [ ] Liczba domków przed hotelem, koszt domku i hotelu, limity zabudowy.
- [ ] Czynsz kolei (1/2/3/4 koleje), elektrowni i wodociągu (jedno / oba, dodatek za miejscowości, domki, hotele).
- [x] Hipoteka zrobiona (zastaw 50%, wykup +10%, brak czynszu, blokady budowy i wymiany). Do ustalenia: czy automatyczna sprzedaż przy ujemnym saldzie ma najpierw zastawiać (obecnie sprzedaje), czy zastaw ma wygasać po czasie.

## Pola specjalne i karty
- [ ] Kwota za przejście i za stanięcie na Starcie (czy ta sama?).
- [ ] Podatek: 10% gotówki; czy zaokrąglać i jak.
- [ ] Zawartość cards.json (treści, kwoty, liczba kart, kolejność / tasowanie).
- [ ] Co się dzieje z kartą wyjścia z więzienia po użyciu (wraca do talii?).

## Gra
- [ ] Gotówka startowa, kwota wyjścia z więzienia.
- [ ] Liczba graczy (min/max), kolejność tur, losowanie kolejności.
- [x] Licytacja: odrzucone kupno trafia na licytację dla wszystkich (rules.json: `auctionsEnabled`, `auctionMinBid`, `auctionMinIncrement`, `auctionSeconds`). Do ustalenia: wartości liczbowe.
- [x] Zegar tury: `turnTimeLimitSeconds` = 90 s od początku tury, liczony od nowa przy każdym rzucie (także po dublu) i po licytacji. Licytacja: 10 s bez nowej oferty.
- [ ] Sprzedaż majątku: cena sprzedaży (pełna cena czy ułamek).
- [ ] Wymiana: limity, czas ważności oferty.

## Technika
- [ ] Wersje pakietów NuGet do potwierdzenia przez `dotnet restore`.
- [ ] Konta i zapisy gier (schemat bazy SQLite).

## Klient
- [x] Edycja ustawień w lobby: zakładki tabelaryczne (zasady, plansza, karty) obok surowego JSON-a, z walidacją serwera; "Przywróć domyślne" działa.
- [x] Zdjęcie pionka można wybrać na ekranie startowym i w lobby (PNG, dłuższy bok 128 px).
- [ ] Domyślny adres serwera: `config/client.json` (TODO: ustalić).
- [x] Serwer wysyła `AllowedCommands`; przyciski klienta tylko ich słuchają.
- [x] Komenda `LeaveRoom` (lobby: usunięcie; gra: bankructwo).
- [x] Budowa, sprzedaż i zastaw przez kliknięcie pola na planszy (okno szczegółów pola).
- [ ] Pakiet SQLitePCLRaw.lib.e_sqlite3 2.1.11 (zależność EF Core SQLite) ma lukę GHSA-2m69-gcr7-jv3q bez poprawionej wersji; ostrzeżenie wyciszone w Directory.Build.props do czasu poprawki.

## Klient: dźwięki i animacje (etap 11)
- Dźwięki tylko WAV przez Windows (`winmm.dll`); nowy dźwięk przerywa poprzedni. MP3 lub miksowanie wielu dźwięków wymagałoby pakietu NuGet (np. biblioteki audio): decyzja użytkownika.
- Czas jednego kroku pionka (500 ms) jest w `config/client.json`. Przy rzucie 12 pionek idzie 6 sekund; do ustalenia, czy skrócić długie ruchy.
- Czy wymiana ma wymagać potwierdzenia także przy wysyłaniu propozycji (teraz tylko przy akceptowaniu).

## Do zrobienia w kolejnych etapach (zamówione przez użytkownika)
- Etap 2: zastaw (Mortgage/Redeem w Core, serwerze i kliencie), czynsz: cały kraj = czynsz podstawowy ×2 (kraj jako całość, bez względu na liczbę miast), kolejne domki zwiększają kwotę (do ustalenia tabela, np. 30→45).
- Etap 3: licytacja po odmowie kupna (wszyscy gracze), limit 90 s na ruch od rzutu kośćmi (reset przy każdym rzucie, także po dublu); zegar liczy od początku tury (bezczynny gracz traci turę).
- Druga talia "Fundusz" jest gotowa (pola 7, 32, 37; 6 kart tymczasowych w cards.json z `"deck": "fund"`). Do ustalenia: docelowe karty i kwoty Funduszu oraz ewentualne dalsze talie.
- [x] Rozłączony gracz: po `disconnectedGraceSeconds` (20 s) serwer pomija jego turę i wycofuje go z licytacji (poza liderem). Do ustalenia: czy po dłuższej nieobecności (np. kilka pominiętych tur) uznać go za przegranego.

