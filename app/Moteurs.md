# MD-002a · Choisir son moteur

La version 0.2.1 s’ouvre sur **Whisper** dans un profil vierge. La préférence mémorisée peut ouvrir le compagnon Chrome à la relance. Aucun moteur ne démarre le micro à l’ouverture. Aucun remplacement automatique en cas de panne.

| Moteur | Fonctionnement |
|---|---|
| Whisper | Traitement CPU local après relâchement. Aucun compagnon. **Arrêter avant 90 s**. Au plafond, la prise peut être perdue. |
| Chrome · Web Speech | Le navigateur peut envoyer la voix à un service distant et nécessiter Internet. L’italique indique l’hypothèse révisable, le romain les segments confirmés. La validation attend l’arrêt et la fin. |

## Trois minutes avec la Capsule

1. Lancer **Ma Dictée MD-002a · Choix du moteur**. Ouvrir Studio, choisir **Maintenir**, puis **Chrome**. Lire l’avertissement. Dans la fenêtre Chrome dédiée, cliquer sur **Autoriser le microphone** si demandé, puis répondre au navigateur. Cette action ouvre et referme brièvement l’entrée pour obtenir l’autorisation. Elle ne lance pas de dictée. Une autorisation limitée à la visite peut devoir être renouvelée.
2. Réduire Chrome sans le fermer. Revenir au Mini, choisir **Capsule → Détacher**, réduire Studio. Placer la Capsule au-dessus du Bloc-notes. Maintenir le micro, attendre **À l’écoute** puis improviser une phrase. Regarder les derniers mots avant de relâcher. Vérifier la phrase dans le Mini. Dicter séparément « Stop, efface le dernier mot ». La flèche ↶ peut restaurer l’effacement.
3. Toucher **Chrome ▾** dans la Capsule et choisir **Whisper**. Ajouter une autre phrase courte au même texte. Elle apparaît après l’arrêt. Revenir à Chrome par le même bouton et accepter l’avertissement. Vérifier dans Studio puis copier. Le collage est volontaire. Fermer et rouvrir, reprendre le secours et vérifier le choix du moteur.

Espace fonctionne aussi sur le micro. Dans l’éditeur, Espace continue d’écrire. Échap rend le focus au micro. Le lecteur reste simulé. Le carnet d’essai reste temporaire.

**Alias et commandes.** « Coucou mon compagnon » donne littéralement `Coucou mon GPTouille<3`. La virgule interne de « Coucou, mon compagnon » peut empêcher la correspondance. « Stop, je réfléchis » reste du texte. Une prise incomplète peut être copiée sans exécuter son contenu. En Chrome, le garde-fou de 150 s interrompt la prise et propose la récupération du texte reçu. Préférer des prises courtes.

## Si Chrome ne répond pas

Le choix indique l’état de la liaison. Revenir dans la fenêtre Chrome dédiée si une permission est attendue. En cas d’échec, cliquer à nouveau sur Chrome dans Studio ou choisir **Réessayer Chrome** depuis le flottant. Une fois l’entrée libérée, il est possible de choisir Whisper. Si l’arrêt reste incertain, fermer le compagnon dédié et relancer Ma Dictée. Ne pas fermer les autres fenêtres de Chrome. Un seul compagnon par machine peut utiliser le port local 48928 à la fois.

Pour **révoquer** le micro, revenir à Whisper. Ouvrir les paramètres du profil Chrome dédié à la recette avec cette commande PowerShell si Chrome est installé dans Program Files.

```powershell
& "$env:ProgramFiles\Google\Chrome\Application\chrome.exe" "--user-data-dir=$env:LOCALAPPDATA\MaDictee\MD-002a\Chrome" "chrome://settings/content/microphone"
```

Dans Confidentialité et sécurité → Paramètres des sites → Microphone, supprimer ou bloquer l’autorisation de `http://127.0.0.1:48928`. [Aide officielle Google Chrome](https://support.google.com/chrome/answer/2693767?hl=fr). Les autres profils Chrome sont indépendants.

Le profil `--recette` est `%LOCALAPPDATA%\MaDictee\MD-002a`. Le sous-dossier `Logs` contient les traces de cette recette. En lancement ordinaire, le journal reste dans `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. **Ctrl+D** ouvre le diagnostic. My Tickets est déconnecté.

## Construction isolée

Windows 11 x64, SDK .NET 10, runtimes Windows Desktop **et ASP.NET Core 10** pour le serveur Kestrel intégré, WebView2 et PowerShell 7. Le choix Chrome nécessite Google Chrome installé dans Program Files, Program Files (x86) ou LocalAppData. Aucune extension ni pack vocal à installer. Les fichiers de Whisper restent requis pour la voie locale. [Sources, licences et empreintes des modèles](Dictée.md).

Depuis la racine du dépôt dans PowerShell 7, dans un nouveau dossier de compilation.

```powershell
$build = Join-Path $PWD 'obj/MD002a/release'
dotnet restore tests/Recette.csproj --artifacts-path $build --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build tests/Recette.csproj --artifacts-path $build -c Release --no-restore
$application = Join-Path $build 'bin/MaDictee/release'
./app/Prepare-Models.ps1 -Destination "$application/models"
Start-Process "$application/MaDictee.exe" -ArgumentList '--recette'
```

Conserver le dossier complet. La page compagnon est intégrée à l’assemblage. Le lancement ordinaire utilise Alpes-Dev. `--essai` utilise un profil temporaire distinct. `--simulation` conserve les phrases d’exemple sur MD-002a-simulation. `--banc` reste réservé au diagnostic MD-001b. Ces deux derniers modes n’ouvrent aucun moteur.

## Banc reproductible

Les tests utilisent une voix de bureau fr-FR déjà disponible, des données fictives et des bureaux Win32 non affichés. Pour les parcours Chrome automatisés, utiliser Node.js 24 et Playwright Core avec le Chrome déjà installé. Le paquet n’est pas utilisé par Ma Dictée. Les tests de navigateur peuvent envoyer le signal fictif au service Web Speech normal. Ne jamais remplacer les échantillons par des données personnelles.

```powershell
./app/Prepare-Models.ps1 -Destination obj/MD002a/models
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tests/Voix.ps1 -Destination obj/MD002a/samples
npm.cmd install --prefix obj/MD002a/browser --cache obj/MD002a/cache --no-audit --no-fund --ignore-scripts playwright-core@1.58.2
node tests/ChromeV13.cjs
node tests/ChromeV13.cjs --track
Push-Location $build
try {
    $t = '.\bin\Recette\release\Recette.exe'
    & $t --sonde
    & $t --compagnon
    & $t --md002a
    & $t --chrome
    & $t --lecture
    & $t --md002
    & $t --take-edges
    & $t --md001c
    & $t --checks
    & $t --md001a
    & $t
    & $t --md001b
} finally { Pop-Location }
```

- Les sondes V13, piste explicite et WebView2 décrivent les événements observés, y compris les résultats négatifs. Le code de sortie de la sonde ne vaut pas preuve de reconnaissance. La V13 est servie sans modification sur le port 48927. Ses observateurs ne remontent que des codes, des temps et un contrôle de correspondance.
- `--compagnon` utilise le vrai lanceur sur un profil neuf au port 48932 et s’arrête à la demande de permission. `--chrome` et `--lecture` utilisent le port 48930. Playwright autorise uniquement le périphérique fictif de l’origine de test dans un profil isolé. Le moteur, le compagnon et les éditeurs sont réels. La première suite vérifie les mots de Grenoble. La seconde compare les deux rendus avec le même WAV.
- `--md002a` injecte des événements déterministes via un vrai WebSocket local sur le port 48931. Le passage à Whisper rejoue le WAV de Grenoble. Aucun besoin de Chrome pour cette suite. Les anciens tests utilisent les mêmes profils jetables qu’auparavant, chacun séparément.
- Les profils de test et les captures restent sous `obj/recette` dans le dossier de compilation. Pour comparer les temps, lancer les suites séparément et noter la charge de la VM. [Rapport et preuves](../reports/MD-002a.md).
