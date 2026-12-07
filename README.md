# Discord Overlay

Nakładka na grę dla Discorda (Windows). Pokazuje, kto jest na Twoim kanale głosowym i kto właśnie mówi, powiadamia o wejściach, wyjściach i wiadomościach. Autor: AKI76PL.

> Nie jest powiązany z Discord Inc. Discord jest znakiem towarowym Discord Inc.

## Co potrafi

- Lista osób z Twojego kanału głosowego: kto mówi, kto ma wyciszony mikrofon lub głośniki, awatary z Discorda.
- Wskaźnik mówienia „Korektor”: słupki skaczą jak w equalizerze. Przy Twoim nicku reagują na prawdziwy poziom mikrofonu (program słucha mikrofonu tylko wtedy, gdy Discord widzi, że mówisz, i nic nie zapisuje). Przy innych osobach animacja jest umowna, bo lokalne RPC Discorda podaje tylko początek i koniec mówienia, a nie głośność. Do wyboru są też style: pulsujący, słupki, statyczny.
- Powiadomienia o wejściach i wyjściach z kanału oraz o wiadomościach, z dźwiękami i czytaniem na głos (TTS).
- Motywy (domyślny „Discord”), edytor motywów, pakiety wyglądu `.dolook`, tryb minimalistyczny.
- Tryb „tylko w grze” i profile gier, bindy dźwięków, podgląd ostatnich wiadomości pod klawiszem, pasek ostrzegający o wyciszonym mikrofonie.
- Źródło dla OBS (przeglądarka) i panel na telefonie w sieci domowej.
- World of Tanks: statystyki graczy z kanału, Aslain, XVM.
- Statystyki czasu na kanałach, archiwum wiadomości, ulubieni i ignorowani, kopia ustawień, podświetlenie RGB.
- Instalacja jednym kliknięciem, autostart z Windows, automatyczne aktualizacje. Interfejs PL / EN / DE.

## Pierwsze uruchomienie

1. Pobierz `DiscordOverlay.exe` ze strony [Releases](https://github.com/aki76pl/discord-overlay/releases) i uruchom.
   Windows SmartScreen może pokazać „System Windows ochronił ten komputer”, bo plik nie jest podpisany. Kliknij „Więcej informacji” → „Uruchom mimo to”.
2. Program zaproponuje instalację w `%LOCALAPPDATA%\Programs\DiscordOverlay` (skrót w menu Start, autostart). Możesz też uruchomić go bez instalacji.
3. Otwórz ustawienia (ikona w zasobniku) → zakładka **Discord** i połącz program z Discordem (poniżej).

## Połączenie z Discordem (jednorazowo, ok. 3 minut)

Nakładka czyta dane z aplikacji Discord działającej na tym samym komputerze (lokalne RPC). Discord wymaga do tego Twojej własnej, darmowej aplikacji w portalu deweloperskim.

1. Otwórz [Discord Developer Portal](https://discord.com/developers/applications), zaloguj się i kliknij **New Application** (nazwa dowolna, np. „Discord Overlay”).
2. W **General Information** skopiuj **Application ID** i wklej w ustawieniach programu, kliknij „Zastosuj”.
3. W zakładce **OAuth2** kliknij **Reset Secret**, skopiuj **Client Secret** do programu, kliknij „Zastosuj”.
4. W **OAuth2 → Redirects** dodaj `http://localhost` i kliknij **Save Changes**.
5. W programie kliknij **Połącz z Discordem** i zatwierdź dostęp w oknie Discorda.

Później program łączy się sam przy każdym starcie. Secret i token są zapisane zaszyfrowane (DPAPI), tylko dla Twojego konta Windows.

**Ograniczenie Discorda:** dane o kanale głosowym dostaje tylko właściciel aplikacji i osoby dodane w **App Testers** tej aplikacji. Znajomi zakładają własną aplikację albo dodajesz ich jako testerów.

## Dane i pliki

- Ustawienia: `%APPDATA%\DiscordOverlay` (inny katalog: zmienna środowiskowa `DISCORD_OVERLAY_DATA_DIR`).
- Odinstalowanie: Ustawienia Windows → Aplikacje → Discord Overlay. Ustawienia zostają na dysku.

## Kompilacja

Wymagany .NET 10 SDK (Windows).

```powershell
dotnet build -c Release
```

Pojedynczy plik exe:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist
```

Test renderowania OBS: `node tests/obs.test.cjs`. Pełny test interfejsu (`DiscordOverlay.exe --design-check`) uruchamia CI na GitHubie; lokalnie otwiera okno ustawień. Podglądy nakładki bez okna: `DiscordOverlay.exe --preview <katalog>`.

Wypchnięcie na `main` buduje exe i tworzy wydanie `v<wersja>` z pliku `DiscordOverlay.csproj`.

## Licencja

MIT — zob. [LICENSE](LICENSE). Projekt wywodzi się z TS6 Overlay Modern tego samego autora.
