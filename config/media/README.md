# Media klienta (dźwięki)

Tu wrzucasz własne pliki. Ich nazwy i ścieżki ustawiasz w `config/client.json` (ścieżki są względem folderu `config`).
Jeśli pliku nie ma, klient po prostu go pomija (brak dźwięku).

| Ustawienie w client.json | Domyślnie | Do czego |
|--------------------------|-----------|----------|
| `diceSound` | `media/dice.wav` | dźwięk rzutu kośćmi |
| `stepSound` | `media/step.wav` | dźwięk każdego kroku pionka (z pola na pole) |
| `purchaseSound` | `media/purchase.wav` | dźwięk kupna pola (odtwarzany, gdy pionek się zatrzyma) |
| `auctionWonSound` | `media/auction_won.wav` | dźwięk wygrania licytacji |
| `chanceImage` | `media/chance.png` | zdjęcie talii Szansa: na polach Szansa i w kontenerze kart na środku planszy |
| `fundImage` | `media/fund.png` | zdjęcie talii Fundusz: na polach Fundusz (7, 32, 37) i w prawym kontenerze kart na środku planszy |
| `diceAnimationMilliseconds` | `1200` | najkrótszy czas animacji kostek (minimum 1000 ms); pionek rusza dopiero po niej |
| `moveStepMilliseconds` | `500` | czas jednego kroku pionka w milisekundach |

Uwagi:
- Format: najlepiej **WAV**; Windows (MCI) zwykle odtworzy też MP3, bez dodatkowych pakietów.
- Kolejność: dźwięk kostek (+ animacja, min. 1 s) → pionek wchodzi na pole → jego dźwięk kroku gra do końca → następny krok → po ostatnim kroku dźwięk zakupu / wygranej licytacji. Nic się nie nakłada.
- Brak pliku kroku = pionek idzie co `moveStepMilliseconds` (jak dotąd). Brak pliku kostek = tylko animacja. Długi dźwięk kroku wydłuża marsz, więc niech będzie krótki.
- Pliki z tego folderu są kopiowane do `bin/.../config/media` przy buildzie.
