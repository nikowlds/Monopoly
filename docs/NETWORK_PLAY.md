# Gra przez sieć (Tailscale)

Serwer jest jeden (u hosta), klienci łączą się z nim po adresie. Najprostsza i najbezpieczniejsza droga bez ruszania routera: wirtualna sieć prywatna **Tailscale** (darmowa dla użytkowania osobistego). Kod gry nie wymaga zmian.

## 1. Jednorazowo: sieć Tailscale
1. Host i każdy gracz instaluje Tailscale (tailscale.com/download) i loguje się kontem (Google/Microsoft/GitHub).
2. Wszyscy muszą być w **jednej sieci ("tailnet")**. Najprościej: host w panelu admin (login.tailscale.com/admin/machines) wybiera swoje urządzenie → *Share...* i wysyła gościom link, albo goście logują się na to samo konto. Gość po zaakceptowaniu zaproszenia widzi komputer hosta.
3. Host sprawdza swój adres: w oknie Tailscale (ikona przy zegarze) albo `tailscale ip -4` → adres w stylu `100.x.y.z`. Można też użyć nazwy komputera z panelu (MagicDNS), np. `komputer-hosta`.

## 2. Host: uruchomienie serwera tak, by słuchał w sieci
Domyślnie serwer słucha tylko na `localhost`. Uruchom go na wszystkich interfejsach:

```
dotnet run --project Monopoly.Server --urls http://0.0.0.0:5000
```
(PowerShell, alternatywa: `$env:ASPNETCORE_URLS="http://0.0.0.0:5000"; dotnet run --project Monopoly.Server`)

Zapora Windows może zapytać o dostęp (Monopoly.Server / dotnet): zezwól dla sieci **prywatnych**. Ruch Tailscale idzie przez wirtualną kartę sieciową, więc jeśli zapora go blokuje, dodaj regułę przychodzącą TCP 5000.

Szybki test u hosta: w przeglądarce `http://localhost:5000/` odpowiada serwer (nawet 404 oznacza, że działa). U gościa: `http://100.x.y.z:5000/` musi dać taką samą odpowiedź, a nie timeout.

## 3. Gracze: klient
1. Uruchamiają `Monopoly.Client`.
2. Na ekranie startowym w polu adresu serwera wpisują `http://100.x.y.z:5000` (adres hosta z Tailscale) i swoją nazwę.
3. Jedna osoba (host lub ktokolwiek) wybiera **Utwórz pokój** i podaje kod; reszta **Dołącz** z tym kodem.

Domyślny adres w polu można zmienić w `config/client.json` (`serverUrl`), żeby gracze nie wpisywali go za każdym razem.

## 4. Typowe problemy
| Objaw | Przyczyna / lekarstwo |
|-------|-----------------------|
| Klient: "nie można połączyć" | serwer uruchomiony bez `--urls` (słucha tylko na localhost); zapora; gość nie jest w tej samej sieci Tailscale (sprawdź `tailscale ping 100.x.y.z`) |
| Działa u hosta, u gościa timeout | zapora hosta blokuje port 5000 |
| Po wpisaniu `https://...` błąd | serwer słucha tylko HTTP; w Tailscale ruch jest i tak szyfrowany, używaj `http://` |
| 401 po zmianie serwera | tożsamość gracza jest zapamiętana osobno dla każdego serwera; klient sam utworzy nową |
| Gra zniknęła po restarcie | zapis jest w `monopoly.db` obok serwera; uruchamiaj serwer z tego samego katalogu |

## 5. Bezpieczeństwo
- Tailscale szyfruje ruch między urządzeniami, więc zwykłe `http` jest tu akceptowalne.
- Nie przekierowuj portu 5000 na routerze i nie wystawiaj serwera publicznie: tożsamość to nazwa + token, bez haseł.
- Host nie musi grać; serwer można uruchomić na dowolnym zawsze włączonym komputerze w tej samej sieci Tailscale.

## 6. Inne opcje (gdyby Tailscale nie pasował)
- Ta sama sieć Wi‑Fi/LAN: jak wyżej, adres lokalny hosta (`ipconfig`) zamiast `100.x.y.z`.
- Tunel Cloudflare/ngrok: publiczny adres `https://...`, obsługuje WebSockets (SignalR).
- VPS: serwer działa stale, ale jest płatny i wymaga wystawienia go publicznie (potrzebne HTTPS).
