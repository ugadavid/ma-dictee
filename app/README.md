# Ma Dictée pour Windows · Alpes

[Mission](../missions/MD-001.md) · [Rapport et captures](../reports/MD-001.md) · [Correctif MD-001a](../reports/MD-001a.md)

## Diagnostic MD-001b

[Convention et exemples](../docs/diagnostic.md) · [Rapport illustré](../reports/MD-001b.md)

Le journal ordinaire se trouve dans `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee\`, même si Studio ne démarre plus. Pour le profil de banc, chercher dans `%LOCALAPPDATA%\MaDictee\MD-001b\Logs\`. Dans toutes les vues, **Ctrl+D** ouvre Diagnostic. Utiliser aussi le Journal ou l’aide, ou cliquer sur les points de la poignée du Mini ou de la Capsule.

### Banc local uniquement

Utiliser des données fictives. Depuis la racine du dépôt, construire sans toucher aux versions antérieures. Lancer le récepteur dans un premier terminal PowerShell.

```powershell
dotnet build .\tests\Recette.csproj -c Release --artifacts-path .\obj\banc
.\obj\banc\bin\Recette\release\Recette.exe --recepteur
```

Le récepteur écoute uniquement sur `127.0.0.1:48731`. Appuyer sur Entrée dans sa console pour l’arrêter. Les reçus locaux restent dans `%LOCALAPPDATA%\MaDictee\MD-001b\Receipts`. Dans un deuxième terminal à la racine du dépôt, lancer la version de recette.

```powershell
.\obj\banc\bin\MaDictee\release\MaDictee.exe --banc
```

Le profil réutilisable de banc vit dans `%LOCALAPPDATA%\MaDictee\MD-001b`. Il conserve sa file lors d’une relance. Le lancement ordinaire et `--essai` ne contactent aucun récepteur. Rien n’est envoyé à My Tickets.

### Tests reproductibles

Après la construction ci-dessus, depuis la même racine, lancer séparément les quatre commandes. Code attendu pour chacune, 0.

```powershell
.\obj\banc\bin\Recette\release\Recette.exe --checks
.\obj\banc\bin\Recette\release\Recette.exe --md001b
.\obj\banc\bin\Recette\release\Recette.exe --md001a
.\obj\banc\bin\Recette\release\Recette.exe
Get-ChildItem docs/examples/*.json | ForEach-Object { Test-Json -LiteralPath $_ -SchemaFile docs/diagnostic.schema.json }
```

Les contrôles sans interface utilisent des horloges injectées et un véritable serveur de boucle locale. Les autres créent leurs propres bureaux invisibles et profils. Ils écrivent sous `obj\recette`, y compris les captures et mesures de rafale. Les tests choisissent leurs ports sans utiliser la file du banc manuel. Les raccourcis clavier et les clics de recette sont injectés dans les vues de test.

Le micro et le lecteur simulent une prise et une lecture. Une prise d’au moins une seconde ajoute une phrase d’exemple. Le carnet de Grenoble est temporaire. Pour transférer le texte dans un autre logiciel, cliquer sur **Copier**, puis coller dans le logiciel de destination.

## Construire

Windows 11 x64, SDK .NET 10 avec Windows Desktop, PowerShell 7.2 ou ultérieur (`pwsh` dans le PATH) et runtime Microsoft Edge WebView2. NuGet doit pouvoir restaurer Microsoft.Web.WebView2 1.0.4370.26 ou le trouver en cache. Depuis la racine du dépôt dans PowerShell, exécuter

```powershell
dotnet build .\app\MaDictee.csproj -c Release
```

[Alpes.ps1](Alpes.ps1) contrôle le SHA-256 de la référence normalisée en LF et génère la page dans `obj`. La compilation la copie sous `web` à côté de l'exécutable. Les polices, SVG et licences sont inclus dans la page. Pour modifier l’intégration, éditer les adaptations dans `app`, puis reconstruire. L’original dans `maquettes` reste intact.

## Lancer

Double-cliquer sur `app\bin\Release\net10.0-windows\MaDictee.exe`. Conserver son dossier complet. Il faut le runtime Windows Desktop .NET 10 et WebView2 sur la machine. Le raccourci de développement de la VM cible directement ce fichier. Fermer Ma Dictée avant de recompiler.

Le stockage local de l’origine virtuelle `https://alpes.example/index.html` se trouve dans le profil WebView2 `%LOCALAPPDATA%\MaDictee\Alpes-Dev`. L’origine est servie par le dossier local, sans serveur. Pour un essai sur profil vierge indépendant, exécuter

```powershell
Start-Process .\app\bin\Release\net10.0-windows\MaDictee.exe -ArgumentList '--essai'
```

Chaque lancement avec cette option utilise un nouveau dossier `MaDictee-<GUID>` sous `%TEMP%`. Les profils de développement et d’essai persistent sur disque. Utiliser uniquement des textes fictifs.

## Rejouer la recette

Sur un bureau interactif à 100 % avec assez de place pour 929 × 973 pixels utiles, depuis la racine du dépôt, exécuter

```powershell
dotnet build .\tests\Recette.csproj -c Release
.\tests\bin\Release\net10.0-windows\Recette.exe
```

Le test ouvre les mêmes fenêtres que l’application sur des bureaux Win32 non affichés. Il crée son propre profil sous `obj\recette`, interrompt volontairement son premier processus enfant après sauvegarde, puis relance un second processus sur le même profil. Les assertions portent sur le DOM, le stockage et les fenêtres natives. Le code de sortie attendu est 0. Les captures WebView2 sont écrites dans `obj\recette`. Les comparaisons Chrome, la frappe au clavier et les gestes sur le bureau sont à reproduire séparément, selon le [rapport](../reports/MD-001.md).

### Tester MD-001a pendant qu’une version précédente est ouverte

Depuis la racine du dépôt, choisir un dossier de compilation distinct de la version utilisée. La première commande construit également l’application. Les deux suivantes exécutent respectivement les tests du correctif et la recette historique.

```powershell
dotnet build .\tests\Recette.csproj -c Release --artifacts-path .\obj\verification
.\obj\verification\bin\Recette\release\Recette.exe --md001a
.\obj\verification\bin\Recette\release\Recette.exe
```

Le correctif se teste avec des profils distincts et une panne d’écriture locale à la suite. Les contrôles clavier et pointeur sont envoyés directement au WebView2 de test. Chaque suite doit sortir avec le code 0. La version construite se trouve sous `obj\verification\bin\MaDictee\release`. Pour ouvrir cette version en parallèle de la précédente, utiliser `--essai` afin d’éviter tout partage du profil en cours.
