# MD-003c · Clavier vocal expérimental

**Recette privée de trois minutes sur CODEX_VM** · [Comparaison et limites](../reports/MD-003c.md)

Utilise des phrases fictives et un brouillon jetable. Vérifie le résultat après chaque arrêt, surtout les premières lettres et les textes longs. La frappe peut être altérée par la cible même lorsque Windows accepte le lot entier. Ne quitte pas le champ avant le résultat.

1. **Première minute.** Lance **Ma Dictée MD-003c · Clavier vocal**. Sur un profil vierge, Whisper et Ma Dictée sont actifs. Choisis Bascule puis **Au curseur**. Détache la Capsule et réduis Studio. Ouvre un brouillon vierge dans ton navigateur habituel, sans extension Ma Dictée active pour la comparaison. Écris « Coucou ! On se retrouve à Lyon demain. » et sélectionne seulement « Lyon ».
2. **Deuxième minute.** Clique sur le micro de la Capsule. Attends **À l’écoute** puis dis « Grenoble ». Essaie le chevron du Mini et reviens à la Capsule. Arrête avec le carré. Vérifie la phrase entière, la ponctuation reconnue, le curseur et le caractère suivant. N’envoie rien. En cas d’écart, vérifie d’abord ce qui est déjà écrit. **Copier la prise** est volontaire. Fermer une alerte ne change jamais la destination.
3. **Troisième minute.** Place le curseur en fin de message et ajoute une courte phrase. Pour comparer Chrome, sélectionne le moteur sur la Capsule puis autorise le microphone du compagnon vocal. Il peut transmettre l’audio à distance. Reviens dans le brouillon avant de démarrer. Ferme Ma Dictée puis relance-la. Le choix reste visible, aucune prise ne reprend. Refais un essai après deux minutes de repos si tu veux vérifier le réveil.

Le raccourci facultatif Ctrl+Alt+F8, F9 ou F10 se règle dans les paramètres pour la session. Relâche les touches après chaque geste. Espace reste disponible dans le champ externe. Pendant l’attente de libération des modificateurs, Échap maintenu annule la frappe. En mode Maintenir, garde le pointeur sur le micro jusqu’au relâchement. Les commandes de modification restent internes. Les retours à la ligne et caractères de contrôle exigent une copie volontaire. Au moindre doute sur le champ, replace le curseur et fais une **nouvelle** prise seulement après avoir vérifié le brouillon.

Les prises externes sont archivées localement avant la frappe. Diagnostic reste accessible par la poignée ou Ctrl+D dans Ma Dictée. Le profil de recette est `%LOCALAPPDATA%\MaDictee\MD-003c`, avec les journaux sous `Logs` et le compagnon vocal sur le port local 48940. My Tickets reste déconnecté.

**Retour à MD-003b.** Ferme la 0.3.3, réactive manuellement la 0.3.2 dans Chrome si elle avait été désactivée, actualise l’onglet de test puis lance **Ma Dictée MD-003b · Liaison automatique**. Le clavier expérimental ne modifie aucune déclaration du témoin. Les instructions ci-dessous concernent cette version antérieure.

## MD-003b · Ouvrir Ma Dictée, dicter, fermer

La version 0.3.2 s’ouvre sur **Whisper** dans un profil vierge. La préférence mémorisée peut ouvrir le compagnon Chrome à la relance. Aucun moteur ne démarre le micro à l’ouverture. Aucun remplacement automatique en cas de panne.

| Moteur | Fonctionnement |
|---|---|
| Whisper | Traitement CPU local après relâchement. Aucun compagnon. **Arrêter avant 90 s**. Au plafond, la prise peut être perdue. |
| Chrome · Web Speech | Le navigateur peut envoyer la voix à un service distant et nécessiter Internet. L’italique indique l’hypothèse révisable, le romain les segments confirmés. La validation attend l’arrêt et la fin. |

## Dictée interne avec la Capsule

1. Lancer **Ma Dictée MD-003b · Liaison automatique**. Dans Studio, choisir **Bascule** et **Chrome**. Lire l’avertissement. Dans le compagnon, cliquer sur **Autoriser le microphone**, puis répondre à Chrome. L’autorisation ouvre et referme brièvement l’entrée. Le compagnon se réduit dès qu’il est prêt. Laisser Chrome ouvert.
2. Revenir au Mini puis choisir **Capsule → Détacher**. Réduire Studio et placer la Capsule au-dessus du Bloc-notes. Cliquer sur le micro, attendre **À l’écoute** puis improviser une phrase de plusieurs lignes. Pendant la prise, cliquer sur le chevron pour lire dans le Mini. Remonter dans le texte, cliquer sur **↓ Direct**, puis sur **−** pour retrouver la Capsule. Cliquer sur le carré pour arrêter. Vérifier le nombre ajouté.
3. Attendre **À l’écoute** puis dicter séparément « Stop, efface le dernier mot ». Si Chrome entend « top » sans le S, la phrase reste du texte. Vérifier le message puis le texte dans le Mini. Essayer **Chrome ▾ → Whisper**, dicter une phrase courte, arrêter puis revenir à Chrome. Le Bloc-notes reste intact jusqu’à une copie et un collage volontaires.

Le compteur près du moteur porte sur la prise. Il peut baisser pendant une révision. Le compteur de la feuille concerne le document validé. L’aperçu en couleur remplace visuellement la sélection, les mots en italique souligné peuvent changer. Le texte définitif peut différer après ponctuation ou développement d’un alias. Le retour positif reste 2,5 s et ne bloque aucune nouvelle prise. Une erreur de sauvegarde nécessite de copier le texte et de vérifier le secours.

**Maintenir** fonctionne aussi avec Espace sur le micro. Espace tenu permet de déplier et replier. Pendant un appui au pointeur, relâcher avant le changement de format. Pour piloter d’une main en parlant, utiliser Bascule. Échap pendant l’écoute annule la prise. En dehors de l’écoute il rend le focus au micro. Dans le texte, Espace écrit. Changer de support, ouvrir le diagnostic ou passer à Studio interrompt la prise. La fermeture du flottant rattache le panneau. Le lecteur reste simulé.

**Alias et commandes.** « Coucou mon compagnon » donne littéralement `Coucou mon GPTouille<3`. La virgule interne de « Coucou, mon compagnon » peut empêcher la correspondance. « Stop, je réfléchis » reste du texte. Une prise incomplète peut être copiée sans exécuter son contenu. En Chrome, le garde-fou de 150 s interrompt la prise et propose la récupération du texte reçu. Préférer des prises courtes.

## Au curseur

Le choix **Ma Dictée ▾** se trouve sous l’onde de la Capsule et du Mini, et sous le micro de Studio. Clique dessus puis sur **Au curseur**. La flèche indique la famille de la fenêtre au premier plan. Le micro vérifie le champ et la sélection au départ. Clique sur la flèche pour revenir au mode interne entre deux prises. Une relance ou le verrouillage oublie la destination.

1. Détache la Capsule en Bascule, réduis Studio et laisse le compagnon réduit. Place le curseur dans un document d’essai du Bloc-notes ou sélectionne quelques mots. Vérifie **→ Bloc-notes**. Clique sur le micro, attends le carré et le début du chrono. Parle, déplie si nécessaire, puis arrête. Évite de déplacer le curseur pendant la prise et la relecture.
2. Pour piloter depuis un champ, active d’abord **Au curseur**, puis ouvre les réglages de Studio. Choisis **Ctrl + Alt + F8**, **F9** ou **F10** avec les mêmes modificateurs. Une pression démarre, la suivante arrête. En cas de conflit, choisis une autre combinaison. Le retour interne libère la touche. Espace et Échap restent locaux. Avec **Maintenir**, garde l’appui sur le micro sans changer de format.
3. Uniquement pour le banc de MD-003, utilise **Ouvrir Chrome dédié** dans les réglages pour le formulaire jetable. Cette fenêtre est indépendante du compagnon vocal et du profil Chrome courant. Garde un seul onglet. Fermer l’application ferme aussi cette fenêtre temporaire. Limite la recette à des données fictives. Les sites avec comptes et éditeurs complexes restent hors validation.

**Résultats.** Une prise externe ordinaire est enregistrée dans l’historique des prises avant l’écriture. Le document du Mini reste celui de Ma Dictée. « Inséré » et « Sélection remplacée » suivent une relecture. Si la cible change, la prise reste dans l’historique. Si le résultat est incertain ou incorrect, regarde d’abord le champ puis utilise au besoin **Copier la prise**. Seul un geste de copie remplace le presse-papiers. Si la sauvegarde échoue, réessaie ou copie avant de quitter. Une relance ne rejoue aucune écriture.

**Correction.** En interne, « Stop, efface le dernier mot » traite notamment les prix, dates, heures, apostrophes, traits d’union et le cœur `<3`. La sélection doit être vide. En externe, seul cet ordre de correction est admis, juste après une insertion vérifiée dans le même champ, avant toute modification ou déplacement. La référence expire au bout de trois minutes au repos. Dans les champs riches et dans ChatGPT, la correction vocale est désactivée. Le compteur de mots reste un indicateur de lecture.

## ChatGPT dans ton Chrome habituel

### Premier chargement, une fois par profil

Ouvre **Ma Dictée MD-003b · Liaison automatique**. Windows est préparé par l’application pour ton compte, sans élévation. Pour utiliser ChatGPT, choisis **Au curseur**. Sous les points du flottant ou Ctrl+D dans Studio, **Où va ma dictée ? → Premier usage dans ChatGPT** donne accès au dossier **chat**. Dans `chrome://extensions`, active manuellement le mode développeur et utilise **Charger l’extension non empaquetée** avec ce dossier. Pour une page déjà ouverte à ce moment, préserve le brouillon avant de la recharger une fois. [Guide Chrome](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world).

La version 0.3.2 a sa propre identité. L’ancienne 0.3.1 peut rester installée pour MD-003a. N’utilise pas son script avec cette version. Garde le dossier chargé au même emplacement.

### Chaque jour

1. Lance Ma Dictée. Le micro est coupé et la destination est interne. Choisis ton moteur. Avec Chrome, autorise le compagnon vocal à la première utilisation et laisse-le réduit. Avec Whisper, aucun compagnon vocal n’est nécessaire.
2. Choisis **Bascule**, détache la Capsule, choisis **Au curseur** et réduis Studio. Dans ton Chrome habituel, place le curseur dans le message ou sélectionne les mots à remplacer. La liaison se fait au retour dans le champ. Attends **→ ChatGPT**. Aucun clic sur l’extension.
3. Lance la prise et arrête-la. Le texte définitif arrive une fois après vérification. La commande de suppression vocale reste indisponible dans ChatGPT. Relis et corrige directement dans le site. L’envoi reste ton choix.
4. Si Chrome est resté au premier plan sans événement de focus, un raccourci immédiat peut donner **Cible non confirmée · micro coupé**. Reviens dans le message et vérifie la flèche. Consulte le diagnostic en cas de doute. **Sans réponse** peut aussi désigner une fenêtre inactive ou un onglet non pris en charge.
5. Pour revenir au document interne, clique sur la flèche. Pour quitter, ferme Studio. Fermer seulement le flottant rattache la vue. L’onglet et son brouillon restent dans Chrome. Au prochain lancement, reviens dans le champ sans recharger la page.

Limites de la voie ChatGPT, 4 096 unités UTF-16 par fragment et 65 536 pour le brouillon. Une modification de cible, de sélection ou de texte pendant la prise entraîne un refus. Après un résultat incertain, contrôle le champ avant toute copie volontaire.

### Retrait

Ferme réellement Ma Dictée puis désactive ou supprime **Ma Dictée · Écrire dans ChatGPT 0.3.2** dans `chrome://extensions`. Si Studio a été interrompu brutalement, ouvre et ferme normalement la même version une fois. La déclaration HKCU propre à cette version est retirée à la fermeture. Le fichier descriptif inactif reste à côté de l’exécutable et peut être supprimé avec le dossier de cette recette après retrait de l’extension. Aucune commande, aucun accès manuel au registre. L’autorisation du micro du compagnon vocal est indépendante.

## Si Chrome ne répond pas

Dans les paramètres de Studio ou sous **Chrome ▾** du flottant, **Afficher le compagnon Chrome** rappelle sa fenêtre. Une fenêtre rappelée reste disponible jusqu’à réduction manuelle ou changement de moteur. Si Windows ne confirme pas son identité ou sa réduction, réduire uniquement la fenêtre dédiée à la main. Le suffixe du titre distingue la fenêtre de ce lancement. Il est indépendant du secret de liaison.

Le choix indique l’état de la liaison. Revenir dans la fenêtre Chrome dédiée si une permission est attendue. En cas d’échec, cliquer à nouveau sur Chrome dans Studio ou choisir **Réessayer Chrome** depuis le flottant. Une fois l’entrée libérée, il est possible de choisir Whisper. Si l’arrêt reste incertain, fermer le compagnon dédié et relancer Ma Dictée. Ne pas fermer les autres fenêtres de Chrome. Un seul compagnon par machine peut utiliser le port local 48938 de la recette à la fois. Le lancement ordinaire garde le port 48928.

Pour **révoquer** le micro, revenir à Whisper. Ouvrir les paramètres du profil Chrome dédié à la recette avec cette commande PowerShell si Chrome est installé dans Program Files.

```powershell
& "$env:ProgramFiles\Google\Chrome\Application\chrome.exe" "--user-data-dir=$env:LOCALAPPDATA\MaDictee\MD-003b\Chrome" "chrome://settings/content/microphone"
```

Dans Confidentialité et sécurité → Paramètres des sites → Microphone, supprimer ou bloquer l’autorisation de `http://127.0.0.1:48938`. [Aide officielle Google Chrome](https://support.google.com/chrome/answer/2693767?hl=fr). Les autres profils Chrome sont indépendants.

Le profil `--recette` est `%LOCALAPPDATA%\MaDictee\MD-003b`. Le sous-dossier `Logs` contient les traces de cette recette. En lancement ordinaire, le journal reste dans `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. **Ctrl+D** ouvre le diagnostic. My Tickets est déconnecté.

## Construction isolée

Windows 11 x64, SDK .NET 10, runtimes Windows Desktop **et ASP.NET Core 10** pour le serveur Kestrel intégré, WebView2 et PowerShell 7. Le choix Chrome nécessite Google Chrome installé dans Program Files, Program Files (x86) ou LocalAppData. L’extension est facultative et sert uniquement à la destination ChatGPT. Les fichiers de Whisper restent requis pour la voie locale. [Sources, licences et empreintes des modèles](Dictée.md).

Depuis la racine du dépôt dans PowerShell 7, dans un nouveau dossier de compilation.

```powershell
$build = Join-Path $PWD 'obj/MD003b/release'
dotnet restore tests/Recette.csproj --artifacts-path $build --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build tests/Recette.csproj --artifacts-path $build -c Release --no-restore
$application = Join-Path $build 'bin/MaDictee/release'
./app/Prepare-Models.ps1 -Destination "$application/models"
# Facultatif pour la dictée native. Requis pour le banc web et l’ancienne cible Chrome dédié.
npm.cmd install --prefix obj/MD003b/browser --cache obj/MD003b/cache --no-audit --no-fund --ignore-scripts playwright-core@1.58.2
foreach ($bin in $application, "$build/bin/Recette/release") {
    Copy-Item -Recurse obj/MD003b/browser/node_modules "$bin/cursor/"
}
Start-Process "$application/MaDictee.exe" -ArgumentList '--recette'
```

Conserver le dossier complet. La page compagnon est intégrée à l’assemblage. Le lancement ordinaire utilise Alpes-Dev. `--essai` utilise un profil temporaire distinct. `--simulation` conserve les phrases d’exemple sur MD-003b-simulation. `--banc` reste réservé au diagnostic MD-001b. Ces deux derniers modes n’ouvrent aucun moteur.

## Banc reproductible

Les tests utilisent une voix de bureau fr-FR déjà disponible et des données fictives. Les anciens bancs utilisent des bureaux Win32 non affichés. **Les essais externes utilisent le vrai bureau actif**. Les lancer sur la VM réservée aux tests, sans document personnel ouvert et sans intervenir pendant les clics. Le banc clique à des emplacements vérifiés sur ses propres fenêtres. Il peut laisser des onglets Bloc-notes jetables nommés MD003-… et les fichiers associés sous le dossier de compilation. Pour les parcours Chrome automatisés, utiliser Node.js 24 et Playwright Core avec le Chrome déjà installé. Le paquet sert aussi au Chrome cible facultatif. Le compagnon vocal garde son propre profil et son propre transport. Les tests de navigateur peuvent envoyer le signal fictif au service Web Speech normal. Ne jamais remplacer les échantillons par des données personnelles.

```powershell
./app/Prepare-Models.ps1 -Destination obj/MD003b/models
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File tests/Voix.ps1 -Destination obj/MD003b/samples
node tests/ChatProtocol.cjs
Push-Location $build
try {
    $t = '.\bin\Recette\release\Recette.exe'
    & $t --registration
    node ../../../tests/Compose.cjs
    node ../../../tests/Atelier.cjs
    node ../../../tests/Atelier.cjs --live
    node ../../../tests/Atelier.cjs --live --after
    # Site réel, uniquement dans le profil neuf non connecté créé par le banc
    node ../../../tests/Compose.cjs --guest --large
    node ../../../tests/Atelier.cjs --guest
    & $t --probe003
    & $t --guard
    & $t --web
    & $t --restart003
    & $t --liveweb
    & $t --direct
    & $t --units

    & $t --sonde
    & $t --compagnon
    & $t --md002b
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

- **MD-003b** utilise le port 48937 au banc ChatGPT, 48935 pour les témoins MD-003 et 48938 en recette. Le relais d’extension utilise les flux standard et un tube nommé local. Aucun port de contrôle Chrome en recette.
- `ChatProtocol.cjs` vérifie le protocole avec les API Chrome simulées. `Compose.cjs` commence par une phrase fixe. `Atelier.cjs` pilote le vrai bureau et les pannes locales, puis teste les deux moteurs avec `--live` (local) ou `--guest` (accueil ChatGPT vierge). Exécuter un parcours à la fois et vérifier chaque code de sortie. Le pilote charge le code du composeur dans un monde isolé de son seul Chrome neuf. Les appels chrome.* et le lancement du relais par l’extension sont doublés. Avec `--after`, le Studio du banc démarre avant le navigateur isolé. Le scénario local `--live` ferme son navigateur en fin de parcours. Ces essais ne valident pas le démarrage du relais par Chrome. Le parcours réel est décrit ci-dessous.
- Pour **Ouvrir Chrome dédié** uniquement, Node.js doit être dans `Programs/nodejs` sous LocalAppData ou dans `nodejs` sous Program Files. Le Chrome cible est celui de Program Files. Le dossier `cursor/node_modules` peut être omis pour le Bloc-notes et les moteurs vocaux seuls.
- `--probe003` vérifie la phrase fixe. `--guard` utilise le vrai Bloc-notes et un décodeur contrôlé. `--web` contrôle les champs du formulaire et les refus. `--restart003` rejoue `--edges003` et rouvre le profil avec les prises conservées. `--direct` et `--liveweb` utilisent le vrai Web Speech sur le WAV ville et `--direct` poursuit avec Whisper sur le WAV grenoble. `--units` vérifie le découpage en interne avec le pont déterministe.
- Les sondes V13, piste explicite et WebView2 décrivent les événements observés, y compris les résultats négatifs. Le code de sortie de la sonde ne vaut pas preuve de reconnaissance. La V13 est servie sans modification sur le port 48927. Ses observateurs ne remontent que des codes, des temps et un contrôle de correspondance.
- `--compagnon` utilise le vrai lanceur sur un profil neuf au port 48932 et s’arrête à la demande de permission. `--chrome` et `--lecture` utilisent le port 48930. Playwright autorise uniquement le périphérique fictif de l’origine de test dans un profil isolé. Le moteur, le compagnon et les éditeurs sont réels. La première suite vérifie les mots de Grenoble. La seconde compare les deux rendus avec le même WAV.
- `--md002b` réunit `--remote` et `--views`. Le premier teste les fenêtres Win32, la dictée réelle et la relance sur le port 48933. Il utilise le lanceur de l’application avec un micro fictif alimenté par `lecture.wav` puis `dernier.wav` avec 800 ms de silence initial pour la commande, et l’accord simulé de Chrome pour ce périphérique de test uniquement. La dernière phase retire cet accord. Les deux Chrome témoins utilisent des profils vides. Le second programme teste la lecture, les gestes et les actions avec des événements Chrome déterministes sur le port 48931 et Whisper réel sur `grenoble.wav`. Exécuter les suites en série pour éviter une concurrence sur le port ou la charge de la VM.
- `--md002a` injecte des événements déterministes via un vrai WebSocket local sur le port 48931. Le passage à Whisper rejoue le WAV de Grenoble. Aucun besoin de Chrome pour cette suite. Les anciens tests utilisent les mêmes profils jetables qu’auparavant, chacun séparément.
- Les profils de test et les captures restent sous `obj/recette` dans le dossier de compilation. Pour comparer les temps, lancer les suites séparément et noter la charge de la VM. [Rapport et preuves](../reports/MD-003b.md).

## Liaison réelle sur un bureau de recette

Réserve cette procédure au développement. La compilation dédiée utilise les mêmes sources de déclaration, de relais, d’édition et de Studio. Seul le banc embarque une entrée WAV, un décodeur contrôlé pour les scénarios déterministes, le réglage de la Capsule et les relevés. Le binaire ordinaire ne contient pas ce pilote. Prérequis, extension 0.3.2 chargée manuellement depuis le dossier stable, modèles et échantillons préparés ci-dessus. Ferme les autres Studio de cette version.

```powershell
$scene = Join-Path $PWD 'obj/MD003b/Banc réel'
dotnet restore app/MaDictee.csproj -p:NativeBench=true --locked-mode --artifacts-path $scene
dotnet build app/MaDictee.csproj -p:NativeBench=true --artifacts-path $scene -c Release --no-restore
$exe = Join-Path $scene 'bin/MaDictee/release/MaDictee.exe'
Start-Process -FilePath $exe -WorkingDirectory $scene -ArgumentList '--fixture','ville'
```

Dans un brouillon vierge dédié au test, saisis « Coucou ! On se retrouve à Lyon demain. », sélectionne Lyon et attends la flèche ChatGPT. Chaque pression sur **Ctrl+Alt+F8** démarre ou arrête la prise. Le banc n’écrit rien sans geste de l’opérateur. Ferme Studio entre deux lancements. Remplace `ville` par `suite` puis `fin` pour compléter le brouillon. Utilise `whisper` pour la reconnaissance réelle de grenoble.wav sans compagnon, `coupure` pour les changements de cible, `panne` pour le défaut de relecture sur une clé jetable. Les données restent sous `obj/recette` du banc. Le port réservé au banc natif est 48939. [Résultats et limites](../reports/MD-003b.md).
