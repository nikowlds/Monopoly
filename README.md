# Monopoly (gra wieloosobowa na komputer)

Gra Monopoly dla 2–6 graczy, rozgrywana w turach przez sieć. Serwer pilnuje zasad i stanu gry, a każdy gracz uruchamia własnego klienta z oknem gry. Teksty w grze są po polsku.

## Co zawiera
- **Monopoly.Core**: logika gry (plansza, tury, czynsze, więzienie, licytacje, hipoteka, handel). Nie zna UI ani sieci.
- **Monopoly.Server**: ASP.NET Core + SignalR + SQLite. Serwer jest autorytatywny, zapisuje gry w `monopoly.db`.
- **Monopoly.Client**: aplikacja okienkowa (Avalonia UI).
- **Monopoly.Contracts**: wspólne DTO i nazwy komend serwera i klienta.
- **Monopoly.Tests**: testy xUnit.
- **config/**: ustawienia gry (`board.json`, `cards.json`, `rules.json`, `client.json`) i własne dźwięki oraz obrazki (`config/media/`, patrz `config/media/README.md`).
- **docs/**: `ARCHITECTURE.md` (budowa i przepływy), `NETWORK_PLAY.md` (gra przez internet), `OPEN_QUESTIONS.md`, `SPEC_COMPLIANCE.md`. Zasady gry są w `CLAUDE.md`.

## Wymagania
- [.NET SDK 10](https://dotnet.microsoft.com/download) (net10.0)
- Windows (klient używa m.in. systemowego odtwarzania dźwięku). Visual Studio Community lub VS Code są opcjonalne.

## Uruchomienie
Polecenia wykonuj w głównym folderze (tam, gdzie leży `Monopoly.sln`).

```
dotnet build
dotnet test
```

**1. Serwer** (jeden na całą grę, na komputerze hosta):

```
dotnet run --project Monopoly.Server --urls http://0.0.0.0:5000
```

Do gry tylko na jednym komputerze wystarczy `dotnet run --project Monopoly.Server` (adres `http://localhost:5000`). Zapis gier trafia do `monopoly.db` w katalogu, z którego uruchomiono serwer.

**2. Klient** (każdy gracz, także host):

```
dotnet run --project Monopoly.Client
```

Na ekranie startowym wpisz nazwę, adres serwera (domyślnie `http://localhost:5000`, zmienisz go w `config/client.json`, pole `serverUrl`) i opcjonalnie wybierz zdjęcie pionka. Jedna osoba tworzy pokój i podaje kod, reszta dołącza z tym kodem. W lobby gospodarz może zmienić ustawienia gry (zasady, plansza, karty) i uruchomić grę.

## Gra przez internet
Najprościej przez Tailscale, bez ruszania routera. Instrukcja krok po kroku: `docs/NETWORK_PLAY.md`. W skrócie: wszyscy w jednej sieci Tailscale, serwer uruchomiony z `--urls http://0.0.0.0:5000`, a w kliencie adres `http://100.x.y.z:5000` hosta.

## Ustawienia i własne pliki
- Wartości liczbowe (ceny, czynsze, kwoty, czasy tur i licytacji) są w `config/*.json`, a gospodarz może je zmienić dla swojego pokoju w lobby.
- Dźwięki (`dice.wav`, `step.wav`, `purchase.wav`, `auction_won.wav`) i obrazki talii (`chance.png`, `fund.png`) wrzucasz do `config/media/`. Brakujące pliki są pomijane.
