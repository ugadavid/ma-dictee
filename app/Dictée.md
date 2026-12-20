# Préparer la dictée locale sous Windows

Ce guide décrit la livraison MD-002. Pour la version courante, suivre [MD-002b, Capsule télécommande](Moteurs.md), notamment pour le profil, les dépendances et les parcours de recette. Les modèles et leur préparation restent identiques.

Windows 11 x64 avec AVX2, .NET 10 Desktop, SDK .NET 10, PowerShell 7 et WebView2 sont ceux du banc. Aucun service à lancer. Le premier téléchargement demande un accès HTTPS à NuGet et Hugging Face. Les commandes suivantes partent de la racine d’un clone propre, dans PowerShell 7. Choisir un répertoire de sortie neuf si une ancienne version tourne encore.

```powershell
$build = Join-Path $PWD 'obj/MD002/final'
dotnet restore tests/Recette.csproj --artifacts-path $build --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build tests/Recette.csproj --artifacts-path $build -c Release --no-restore
$application = Join-Path $build 'bin/MaDictee/release'
./app/Prepare-Models.ps1 -Destination "$application/models"
Start-Process "$application/MaDictee.exe" -ArgumentList '--recette'
```

Conserver le dossier complet, notamment `web`, `runtimes` et `models`. Le script [Prepare-Models.ps1](Prepare-Models.ps1) épingle les révisions des fichiers multilingue et de détection. Il vérifie le SHA-256 avant de remplacer un modèle. Les fichiers valides sont réutilisés. [LocalWhisper.cs](LocalWhisper.cs) vérifie à nouveau les deux empreintes avant la première écoute. En cas d’erreur, fermer cette version, relancer la préparation dans le même dossier puis rouvrir l’application. Le démarrage de l’application ne télécharge rien. La reconnaissance reste locale, même sans connexion.

## Provenance

Les versions et empreintes de paquets sont dans [le verrou de l’application](packages.lock.json) et [celui des tests](../tests/packages.lock.json). Conserver les notices des auteurs si une distribution est envisagée.

| Élément | Provenance, rôle et licence |
|---|---|
| WebView2 1.0.4370.26 | [SDK Microsoft](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4370.26) sous licence Microsoft, rendu d’Alpes |
| NAudio.WinMM 2.2.1 | [NAudio](https://github.com/naudio/NAudio), MIT, entrée WinMM par défaut en PCM 16 bits mono à 16 kHz |
| Whisper.net et Whisper.net.Runtime 1.9.6 | [Whisper.net](https://github.com/sandrohanea/whisper.net) et [whisper.cpp](https://github.com/ggml-org/whisper.cpp), MIT, inférence CPU locale |
| ggml-base.bin | [Whisper multilingue](https://github.com/openai/whisper) sous licence MIT, [conversion GGML](https://huggingface.co/ggerganov/whisper.cpp), 147 951 465 octets |
| ggml-silero-v5.1.2.bin | [Silero VAD](https://github.com/snakers4/silero-vad), MIT, [modèle converti](https://huggingface.co/ggml-org/whisper-vad), 885 098 octets |

## Utiliser la Capsule

- `--recette` conserve le profil local `%LOCALAPPDATA%\MaDictee\MD-002` et son sous-dossier `Logs`. Sans argument, le profil est Alpes-Dev et les journaux restent sous `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. `--essai` utilise un profil temporaire distinct à chaque lancement. My Tickets reste déconnecté.
- Dans Studio, sélectionner **Maintenir** ou **Bascule**. Revenir au Mini puis choisir Capsule et Détacher. Réduire Studio. Attendre **À l’écoute** avant de parler. Relâcher ou cliquer de nouveau pour couper. Le résultat arrive après **Transcription…**. Le bouton Copier transfère le texte au presse-papiers. Le collage est manuel. Le lecteur reste simulé.
- Si l’entrée manque, rediriger le micro vers Windows dans la session de la VM et vérifier le périphérique d’entrée par défaut. Vérifier également Paramètres → Confidentialité et sécurité → Microphone → accès des applications de bureau. Cliquer à nouveau après correction. **Ctrl+D** ouvre le diagnostic.
- En ponctuation dictée, dire par exemple « bonjour virgule à demain point ». Une commande doit être seule dans la prise. Essayer « Stop, efface le dernier mot » en articulant. Vérifier le résultat avant de poursuivre. « Stop annule » s’applique à la dernière dictée encore intacte. La flèche ↶ peut aussi défaire un effacement. « Stop reprise » remplace la dernière dictée quand la suivante aboutit. En Maintenir, appuyer de nouveau. En Bascule, garder le focus sur le micro pour la réouverture.
- `--simulation` utilise le profil séparé MD-002-simulation et les phrases d’exemple. `--banc` conserve la simulation et le banc local MD-001b. Aucun de ces modes ne bascule vers le micro.

## Reproduire les mesures et la recette

Le banc fabrique des WAV fictifs à partir de [phrases.json](../tests/phrases.json) avec une voix de bureau fr-FR déjà disponible dans Windows PowerShell 5.1. Sur la VM il s’agit d’Hortense. Cette voix sert uniquement à fabriquer les données de test. Le lecteur de l’application ne l’utilise pas. Les transcriptions exactes peuvent varier avec la voix ou le CPU. Les mesures de console concernent uniquement ces phrases fictives. Ne jamais substituer des enregistrements personnels.

```powershell
# Après la compilation ci-dessus
./app/Prepare-Models.ps1 -Destination obj/MD002/models -Compare
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tests/Voix.ps1
Push-Location $build
try {
    $test = '.\bin\Recette\release\Recette.exe'
    & $test --mesure base
    & $test --mesure small-q5_1
    & $test --md002
    & $test --take-edges
    & $test --md001c
    & $test --checks
    & $test --md001a
    & $test
    & $test --md001b
} finally { Pop-Location }
```

L’option `-Compare` ajoute Small Q5_1 uniquement au banc. Les tests cherchent `../models` et `../samples` depuis le dossier de compilation. Les profils, mesures et images sont sous `obj/recette` dans ce dossier. Chaque suite doit sortir avec le code 0. Le banc utilise des bureaux Win32 invisibles, une entrée de test injectée et des profils neufs. La vérification de reprise relance le même profil. Les anciennes suites conservent leur simulateur déterministe. Seuls leurs récepteurs locaux de test sont utilisés.

[Rapport MD-002](../reports/MD-002.md) · [Diagnostic](../docs/diagnostic.md)
