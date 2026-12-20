# Ma Dictée 0.3.4 · Recette du clavier vocal

## Trois minutes avec le DJI

1. **Première minute.** Choisir le DJI comme entrée dans Windows. Lancer **Ma Dictée MD-003d · Clavier vocal** sur le bureau. Au premier démarrage, Chrome est présélectionné pour la voix et Ma Dictée pour le texte. Le micro est coupé. Chrome Web Speech peut transmettre la voix à un service distant et nécessite généralement Internet. Pour rester en local, choisir Whisper. Si Chrome est absent, l’application propose Whisper. Pour essayer Chrome, accepter le choix puis autoriser le micro dans le compagnon de reconnaissance. Une fois prêt, il se réduit. On peut le retrouver dans les réglages. Dicter une courte phrase en interne.
2. **Deuxième minute.** En Bascule, détacher la Capsule, choisir **Au curseur** et réduire Studio. Dans un brouillon jetable, saisir « Le train pour Lyon part demain. » et sélectionner Lyon. Cliquer sur le micro, dire « Grenoble », ouvrir le Mini, revenir à la Capsule et arrêter. Garder le champ actif jusqu’au verdict, même après l’arrêt du micro. Contrôler le mot entier, les espaces et la suite de la phrase. Taper une lettre témoin au curseur. Ne rien envoyer.
3. **Troisième minute.** Revenir à la fin du brouillon, essayer une autre phrase courte. Pour basculer au clavier, choisir Ctrl+Alt+F8, F9 ou F10 dans les réglages de la session et relâcher les touches. Espace reste au champ actif. En mode Maintenir, garder le bouton micro enfoncé, puis relâcher. Revenir explicitement sur **Ma Dictée** et retrouver le texte interne.

Les choix de moteur et de destination sont mémorisés. Le champ et le raccourci ne sont jamais repris à la relance. La fermeture d’une alerte ne change pas la destination. Ne pas dicter dans une zone confidentielle.

## Si le résultat surprend

La frappe avance par graphème. Une longue prise peut prendre plusieurs secondes. Une application peut ignorer ou réécrire des caractères. Une annulation native ne restaure pas systématiquement la sélection initiale. Un changement de cible, de curseur ou une touche maintenue peuvent interrompre l’écriture. Échap pendant la frappe demande l’arrêt de la suite. Les commandes internes et les textes avec retours à la ligne ne sont pas exécutés à l’extérieur.

En cas d’alerte, **vérifier le texte déjà écrit** avant de choisir **Copier la prise**. La copie volontaire contient la prise complète. Ne pas la coller à la suite d’un fragment déjà présent. En cas de panne du secours, copier ou réessayer la sauvegarde avant de quitter. Aucune reprise automatique. Dans Studio, Ctrl+D, ou la poignée du flottant, ouvre le [diagnostic](../docs/diagnostic.md). « Quelque chose n’a pas fonctionné » rassemble deux minutes de contexte technique. My Tickets reste déconnecté.

- Recette sur CODEX_VM avec `--recette` · `C:\Users\codex\AppData\Local\MaDictee\MD-003d\Logs`.
- Développement sans argument · `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. Profil séparé `%LOCALAPPDATA%\MaDictee\Clavier-Dev-034`.
- `--essai` crée un profil temporaire distinct. Préserver les journaux utiles avant tout nettoyage.

## Compilation Windows x64

Utiliser le SDK .NET 10, les runtimes Desktop et ASP.NET Core 10, PowerShell 7 et WebView2. Chrome est facultatif pour Whisper. Depuis une copie neuve à la racine du dépôt, exécuter dans PowerShell les commandes suivantes.

```powershell
dotnet build app/MaDictee.csproj -c Release
$bin = 'app/bin/Release/net10.0-windows'
./tests/Verifier-Clavier.ps1 $bin
./app/Prepare-Models.ps1 -Destination "$bin/models"
& "$bin/MaDictee.exe" --essai
```

La préparation vérifie les empreintes des modèles Whisper base multilingue et Silero. Elle peut nécessiter un téléchargement initial. Sur une machine avec des lanceurs existants, construire dans une nouvelle arborescence avec `--artifacts-path obj/essai` et utiliser `obj/essai/bin/MaDictee/release` comme dossier de sortie.

## Banc de développement

Sur un bureau de test Windows libre, sans document personnel ouvert dans le Bloc-notes, prévoir une voix de bureau française installée. Les tests de frappe utilisent réellement le premier plan. Ne pas intervenir pendant les séries. Chrome transmet uniquement le WAV synthétique lors du test Web Speech. Le banc et ses injections ne font pas partie de la livraison.

```powershell
dotnet build tests/Clavier.csproj -c Release --artifacts-path obj/atelier/run
./app/Prepare-Models.ps1 -Destination obj/atelier/models
powershell.exe -NoProfile -File tests/Voix.ps1 -Destination obj/atelier/samples
Push-Location obj/atelier/run
$test = './bin/Clavier/release/Clavier.exe'
& $test --measure forms 4 1 cadenceForms
& $test --measure forms default 10 finalForms
& $test --measure note 4 1 cadenceNote
& $test --measure note default 10 finalNote
& $test --scene positive
& $test --scene board
& $test --scene tail
& $test --restart
& $test --scene whisper
& $test --scene chrome
Pop-Location
```

Lire chaque code de sortie séparément. Les séries CSV comptent aussi la frappe suivante et le retour à l’état initial. Les scènes board et tail attendent des échecs protégés. Consulter le [rapport](../reports/MD-003d.md) pour le témoin historique et les limites. Après chaque mission, inventorier et fermer uniquement ses propres bancs, vérifier leurs ports, conserver les preuves, journaux et versions utiles puis retirer les fichiers fictifs et sorties temporaires identifiés avec certitude.
