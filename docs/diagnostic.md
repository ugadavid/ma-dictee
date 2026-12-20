# Diagnostic commun v1 · pilote Ma Dictée

[Schéma JSON](diagnostic.schema.json) · [Événement](examples/event.json) · [Signalement humain](examples/report.json) · [Automatique](examples/automatic.json) · [Reçu local](examples/receipt.json)

## Convention indépendante du langage

Le journal local est une suite de documents JSON UTF-8 séparés par LF, un événement par ligne. `schema: 1` identifie le contrat. Un consommateur qui ne connaît pas la version écarte le document. Les codes sont stables et indépendants de la langue de l’interface. Les exemples sont synthétiques.

| Champ | Sens |
|---|---|
| utc, product | Instant UTC RFC 3339 à fractions de seconde. Produit, plateforme, version exacte, UUID de build et environnement. |
| session, operation | UUID aléatoires renouvelés par lancement et par demande. Garder la même opération lors d’un passage entre composants. |
| component, view | Émetteur et vue de départ. |
| action, step, lastStep | Intention, étape attestée et étape précédente. Commencer par request et terminer par finish. L’absence de fin exige un examen. |
| expected, observed | Comparer au résultat métier prévu. Un appel sans exception peut aboutir à mismatch. Une étape pending ne prouve aucun succès. |
| durationMs | Temps écoulé depuis réception de la demande, mesuré sur horloge monotone. |
| level, cause | info, slow, error ou critical. none sans anomalie, unknown faute d’explication, see_previous_step pour une erreur déjà décrite. |
| error | Type, code et jusqu’à cinq noms de fonctions autorisés. Aucune chaîne de message ou pile brute. |
| group | Compteur cumulé, premier et dernier instants. Une panne compte une fois, même si plusieurs protections interviennent. |

Une annulation volontaire (cancelled), une prise courte (short), un conflit de révision (conflict), un refus (refused) ou une protection (kept_copy_available) ne sont pas des pannes supplémentaires. Distinguer une erreur (failed), un résultat incohérent (mismatch), une réponse lente (slow), une échéance sans réponse (timeout) et une opération interrompue (interrupted). Ne jamais déduire une exception d’un silence.

### Partage

Un signalement rassemble un identifiant stable `reportId`, un produit, une origine human ou automatic, un motif, la vue, l’instant figé, le compteur et son intervalle, des faits filtrés et un indicateur de lacune. Seul l’humain peut ajouter expected et actual en texte libre. Les deux champs sont modifiables avant validation. Retirer les traces donne `facts: []`. Les fichiers bruts restent locaux. L’aperçu manuel est la chaîne UTF-8 transmise après validation du contenu contre l’instantané conservé par l’hôte.

Un reçu confirme la prise en charge d’un identifiant par la destination. Le récepteur de test répond HTTP 200 avec reportId et receiptId déterministe, préfixé LOCAL-. Il conserve le reçu, sans le commentaire, dans un fichier par UUID. Un rejeu renvoie ce même reçu. Un **ticket** est un objet du service distant dont seule sa réponse pourrait confirmer la création. Un **incident** peut regrouper plusieurs signalements ou tickets après qualification. Le banc ne crée ni ticket ni incident.

### Avant un deuxième client et My Tickets

Valider avec le service l’identité par application et par environnement, les autorisations minimales, l’enrôlement, la révocation et la rotation des moyens d’authentification. Convenir ensemble du schéma accepté et de ses migrations, des limites de taille et de débit, du consentement, de la conservation et de la suppression. Spécifier la portée et la durée de la déduplication, les codes transitoires et permanents, les délais de rejeu, la preuve de réception, le lien éventuel au ticket et les règles de regroupement en incidents. Éprouver le tout dans un environnement qualifié. Aucun chemin de migration de la file de test n’est prévu.

## Adaptation Windows de Ma Dictée

### Capsule télécommande · MD-002b

Le profil de recette 0.2.2 écrit dans `%LOCALAPPDATA%\MaDictee\MD-002b\Logs`. Le dossier ordinaire reste `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. Ctrl+D et « Quelque chose n’a pas fonctionné » conservent les deux dernières minutes. My Tickets reste déconnecté.

L’action `companion` distingue le résultat Windows `visible`, `minimized` ou `manual`. Une fenêtre ambiguë ou une réduction non confirmée produit `window_unverified`. Les changements de format sont corrélés à la prise par `move/mini` ou `move/slim`. L’action `format` vérifie séparément le rendu. Le lien et la permission apparaissent dans le suivi vocal. Une seule fin de prise est enregistrée. Aucune hypothèse, clé, mesure de niveau ou valeur de compteur n’est journalisée.

### Deux moteurs · MD-002a

Pour la recette 0.2.1, chercher dans `%LOCALAPPDATA%\MaDictee\MD-002a\Logs`. Le dossier ordinaire reste `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. Ctrl+D, le bouton « Quelque chose n’a pas fonctionné », l’aperçu des deux dernières minutes, la copie et le dossier restent accessibles. Aucun transport My Tickets.

Sur l’UUID d’une prise, lire `engine` pour la demande, `link` pour la voie locale ou la liaison et `used` pour le moteur engagé. `permission/windows` signifie que l’accès dépend du pilote Windows. Pour Chrome, `permission/granted` atteste une piste obtenue. `service/ready` puis `capture/ready` distinguent démarrage et audio. Une erreur préalable peut laisser `used` absent. Le premier provisoire produit un seul `interim/ready`. Aucune hypothèse ni mesure de niveau n’est journalisée.

Pour Chrome, `stop/pending` marque la demande, `release/verified` le passage de la piste à l’état terminé, `stop/verified` la fin normale. Après `final`, suivre `decision`, `verify`, `archive` pour une dictée ordinaire, `protect` puis l’unique `finish`. Le résultat `stored_partial` indique une mutation relue avec une sauvegarde incomplète. Regarder aussi l’opération `draft`. Les ordres ne créent pas d’entrée d’historique.

Une interruption peut produire `network`, `no_speech`, `denied`, `absent`, `disconnected`, `stop_timeout`, `open_timeout`, `protocol`, `revision` ou `incomplete`. Si la fin de la piste n’est pas attestée, la capture reste bloquée. Fermer le compagnon dédié et relancer l’application. La liaison attend au maximum 16 s au lancement, 45 s pour une autorisation en cours, 9 s pour l’ouverture de la prise et 6,5 s après arrêt, avec un contrôle toutes les 500 ms. À 150 s la prise Chrome est interrompue avec récupération proposée si du texte est disponible. L’échéance globale du suivi reste de 180 s. [Exemple d’incident expurgé](../reports/MD-002a/incident.md).

### Dictée locale MD-002

Le profil réutilisable `--recette` place son journal dans `%LOCALAPPDATA%\MaDictee\MD-002\Logs`. Le dossier ordinaire reste `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. Ctrl+D et « Quelque chose n’a pas fonctionné » restent disponibles dans les cinq configurations. La recette vocale n’a ni transport ni file My Tickets.

Une prise utilise un UUID de `request` à l’unique `finish`. Le temps de chaque étape est cumulé depuis la demande. Pour un parcours complet, on retrouve dans l’ordre les étapes suivantes.

| Étapes | Ce qu’elles établissent |
|---|---|
| `model`, `open`, `capture/ready` | Attente du modèle vérifié, demande d’entrée, démarrage confirmé |
| `signal/ready` | Premier tampon dépassant le seuil de niveau. Ce repère ne prouve pas qu’il contient de la parole. Aucun événement par tampon. |
| `stop/pending`, `stop/verified`, `decode` | Arrêt demandé, rappel reçu et source libérée avant le calcul |
| `final`, `decision` | Silence ou résultat confirmé, puis dictée ou commande. Aucun mot ni type d’ordre dans les faits. |
| `verify`, `protect`, `finish` | Relecture des vues, secours ou restauration, résultat de la prise. Les écritures de brouillon ont aussi leur opération `draft`. |

`inserted` confirme la mutation du document. `applied` confirme une modification par ordre. `armed` prépare une reprise. Un `protect/refused` après `verify/verified` laisse le texte inséré disponible à la copie. `silence`, `cancelled`, `refused` et `conflict` ne publient aucune prise. En cas d’écart, suivre `protect` puis `finish/mismatch`. Les refus et pertes de périphérique remontent avec un code fixe (`absent`, `denied`, `busy`, `open`, `lost`). Les autres causes comprennent `model`, `decode`, `limit` et les délais `model_timeout`, `open_timeout`, `stop_timeout`, `decode_timeout`. Si la cause reste inconnue, lire `lastStep`.

Le chargement est borné à 20 s par demande, l’ouverture à 8 s, la capture à 90 s, l’absence de tampons à 2,5 s, le rappel de fin à 2 s avec 250 ms de marge pour la libération, le calcul à 45 s. L’échéance globale du suivi est de 180 s. Un retour tardif ne peut plus publier. Les tests utilisent exclusivement des sons et marqueurs fictifs. [Protocole](../app/Dictée.md).

### Suivi commun

[Construction et lancement](../app/README.md) · [Recette illustrée](../reports/MD-001b.md)

| Lancement | Profil et journal | Transport |
|---|---|---|
| Normal, development | Profil historique Alpes-Dev. Logs dans `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee\` | My Tickets non connecté |
| `--essai`, trial | Nouveau `%TEMP%\MaDictee-<UUID>\Logs\` par lancement | My Tickets non connecté |
| `--banc`, bench | Profil réutilisé `%LOCALAPPDATA%\MaDictee\MD-001b\`, sous-dossier Logs | Uniquement POST HTTP vers `127.0.0.1:48731/reports` |
| Tests, test | Dossiers UUID sous `obj/recette`, chacun avec Logs | Désactivé ou port éphémère sur 127.0.0.1 |

Même sans interface, les chemins ci-dessus permettent de retrouver les fichiers `md-AAAAMMJJ-NNNNNN.jsonl`. Le chemin réel est dépliable dans Diagnostic. En cas d’échec de démarrage de WebView2, l’alerte indique aussi le dossier prévu. Le build correspond au ModuleVersionId de l’assemblage MaDictee. Conserver la page issue de la même compilation avec l’exécutable.

### Lecture d’une panne

Ouvrir **Diagnostic** par Ctrl+D, par le Journal ou l’aide, ou d’un clic sur les points de la poignée. Le journal technique affiche les événements récents de la session en ordre inverse. Déplier un événement pour lire les codes, copier le diagnostic ou ouvrir le dossier pour remonter plus loin. Le Journal d’activité garde son usage propre.

Exemple PowerShell pour le profil de banc, après fermeture de Ma Dictée.

```powershell
$logs = Join-Path $env:LOCALAPPDATA 'MaDictee\MD-001b\Logs'
$events = Get-ChildItem $logs -Filter 'md-*.jsonl' | Sort-Object Name | Get-Content | ConvertFrom-Json
$failure = $events | Where-Object { $_.action -eq 'erase' -and $_.error } | Select-Object -Last 1
if ($failure) {
  $events | Where-Object operation -eq $failure.operation |
    Select-Object utc,view,step,observed,cause,error,group
  $events | Where-Object { $_.session -eq $failure.session -and $_.action -eq 'close' } |
    Select-Object utc,step,observed,cause
}
```

La chronologie attendue est request, write/pending, write/failed (par exemple QuotaExceededError, 22), puis finish/kept_copy_available. La fermeture a son propre UUID. Son avertissement est suivi de cancelled si la personne reste ou de user_discard si elle accepte la perte. Un nouveau clic est une nouvelle tentative.

### Points de contrôle et limites

| Action | Délai | Contrôle |
|---|---:|---|
| startup | 20 s | WebView2, navigation et disponibilité de l’éditeur et des commandes |
| draft | 3 s | Relecture exacte de l’enregistrement sérialisé avant de déclarer le secours disponible |
| erase | 4 s | Écriture si requise puis deux éditeurs vides, ou valeur conservée et copie accessible |
| close | 5 s | Réponse du script puis décision Windows. Pas de délai sur la décision humaine |
| save, open | 4 s | Relecture de l’enregistrement, puis valeur restaurée à l’ouverture |
| copy | 5 s | Promesse acceptée, jamais de lecture du presse-papiers |
| detach, dock, format | 4 s | État du DOM et, pour le flottant, visibilité WinForms, premier plan permanent et dimensions |
| take | 180 s | Comparer le document attendu et les positions de sélection dans Studio et le Mini avant publication. Vérifier la restauration en cas d’écart. |
| runtime, lifecycle | 5 s | Erreurs JS et promesses, processus WebView2, exception native et fin du lancement |

Pour une prise simulée, `short` indique une durée inférieure à une seconde. `inserted` confirme le remplacement exact de la sélection, y compris si le texte résultant est identique. Un écart silencieux produit `finish/mismatch` de cause `inconsistent`, une exception produit `finish/failed` avec sa cause filtrée. Sur le même identifiant, `protect/verified` atteste la restauration et `protect/refused` indique qu’elle n’a pas été confirmée. Seule la fin en échec incrémente le groupe. Une insertion validée peut être suivie d’une panne d’archivage ou du secours, identifiable par `archive` ou l’opération `draft`. Texte, plage, fragment et contenu relu restent hors diagnostic, sans empreinte. [Recette MD-001c](../reports/MD-001c.md).

Le contrôle tourne toutes les 500 ms sur le fil Windows, sauf la fermeture qui limite directement l’attente du script. Une réussite après la moitié du délai est lente. Une interface entièrement gelée peut aussi retarder le contrôle. Le temps est mesuré depuis l’arrivée de la demande chez l’hôte, pas depuis le contact physique. Le système ne confirme ni la lecture d’un pixel par l’utilisateur, ni le collage dans un logiciel tiers, ni la persistance physique après coupure de courant. Les événements natifs fatals restent fatals. Une perte avant démarrage du runtime échappe au journal.

Le pont n’accepte que la page locale de Studio, des commandes de forme et taille bornées, des UUID et des codes autorisés. Le flottant garde les gestionnaires du document principal. Les cadres JS sont choisis parmi des noms connus. Aucun contenu audio, texte saisi, alias, nom de session, titre de fenêtre, chemin, frappe, presse-papiers, message d’erreur brut ou copie du Journal d’activité dans les événements. Seul le formulaire confirmé peut contenir du texte volontaire. Utiliser des données fictives, y compris dans les commentaires.

### Conservation et lacunes

- Un consommateur en arrière-plan et un verrou par dossier sérialisent les écritures. Rotation UTC par jour et au-delà de 512 Kio par fichier, purge à l’écriture après 7 jours ou pour rester sous 8 Mio de JSONL. Les variables de processus `MD_LOG_KB` (1 à 4096), `MD_LOG_DAYS` (1 à 90), `MD_LOG_MB` (1 à 128) règlent ces limites. Le plafond de fichier reste inférieur ou égal au total.
- Le tampon mémoire circulaire garde 256 événements. Le bouton de signalement fige à réception les 120 dernières secondes incluses de la session, y compris les succès. L’instant reste fixe pendant la rédaction. En cas de rafale ou de trou de journalisation, l’aperçu signale la lacune. Fermer sans confirmer ne laisse aucun commentaire dans la file.
- La file d’écriture du journal est limitée à 512 événements et 128 opérations peuvent être suivies simultanément. En panne ou débordement, des lignes peuvent manquer. Le mode dégradé permet de copier les faits en mémoire. L’écriture est retentée aux événements suivants sans générer d’erreur récursive. Les lignes manquées ne sont pas réinjectées. À la sortie, l’attente du journal est bornée à 1,5 s.
- Au lancement, sous verrou, la fin sans LF est retirée et les lignes JSON invalides sont ignorées avec indication de lacune. Les sessions encore vivantes ont un témoin Windows supprimé à la fermeture du handle. Pour la dernière session terminée, une fin sans shutdown propose le dernier contexte disponible, le nombre d’opérations ouvertes et l’UUID pour les retrouver. Cause inconnue. Une fermeture propre termine les opérations restantes par interrupted avant shutdown. Rotation, arrêt brutal ou disque inaccessible peuvent limiter cette reconstitution.

### Décision, file et reçu du banc

Hors banc, pas d’adaptateur actif et aucune file distante. Sur le banc, les informations restent locales. Les anomalies de même action, cause et observation sont cumulées par lancement (les échecs write du secours partagent une famille). Au troisième événement, un signalement automatique unique contient les faits de l’opération et le compteur. Les compteurs restent dans le journal au-delà du seuil. Maximum 256 familles avant réinitialisation. Une panne critique de démarrage, de processus WebView2 ou une exception fatale est éligible immédiatement, au mieux des possibilités avant arrêt. Aucune panne du transport n’alimente cette décision.

La file est distincte du journal, sous `Queue\<environnement>\loopback-<port>\queue.json` dans le profil. Remplacement atomique sous verrou. Au plus 16 dossiers non reçus et 8 reçus récents, 4 Mio pour l’état sérialisé. Le commentaire confirmé peut rester en clair dans la file jusqu’au reçu, à la suppression ou à l’expiration. Le corps est retiré après reçu. La limite d’âge est de 48 h à partir de la mise en file, contrôlée uniquement pendant le fonctionnement. Saturation ou échec de mise en file peuvent perdre un automatique. Le formulaire humain reste copiable si l’écriture échoue. La suppression ne rappelle pas une requête déjà partie.

Délai HTTP de 2 s, quatre tentatives automatiques au maximum, intervalles de 3, 9 et 27 s à partir du début de chaque essai. Les 4xx sauf 408 et 429 arrêtent les essais. Les autres échecs, les délais et les reçus incohérents sont réessayés. Réessayer réarme explicitement le cycle avec le même UUID. La relance reprend le même échéancier. Le banc local sans authentification est réservé au poste de test isolé. Pas de proxy, de redirection, d’appel My Tickets ni de reprise de cette file par un autre canal.

### Au curseur · 0.3.0

Le raccourci MD-003 utilise `%LOCALAPPDATA%\MaDictee\MD-003\Logs`. Le lancement ordinaire conserve `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. Ctrl+D et le menu du flottant donnent accès au diagnostic. « Quelque chose n’a pas fonctionné » fige les deux minutes précédant le clic. Le commentaire et la prévisualisation restent sous contrôle humain. My Tickets reste déconnecté.

Une prise conserve son UUID pendant les changements de format. Les faits `gesture` (hold ou switch), `destination`, `target` (notepad, edit ou web), `engine`, `used`, `archive`, `method` et `readback` précisent le trajet. `replace_selection` désigne le message Windows adressé au contrôle identifié et `dom` l’action dans le contexte isolé du Chrome dédié. Les durées sont cumulées depuis la demande. Une demande acceptée reste une étape intermédiaire.

| Dernière observation | Interprétation |
|---|---|
| archive / failed avant action | La sauvegarde n’est pas attestée. Envoi suspendu. |
| readback / lost | Cible invalidée avant l’action. Aucun renvoi. |
| readback / unknown | L’action a été demandée. Contrôler le champ avant toute copie. |
| readback / mismatch | L’effet observé diffère du résultat attendu. |
| readback / verified | Le contrôle ciblé a été relu. Voir aussi la fin de prise pour la protection locale. |

Les faits techniques ne transportent ni titre, ni PID ou identifiant de fenêtre, ni emplacement du document, ni extrait du champ ou de la dictée. La transcription finale externe est dans l’historique local des prises, distinct des journaux. [Exemple d’écart reproduit](../reports/MD-003/incident.md).

## MD-003a · Où va ma dictée ?

Depuis le flottant ou Ctrl+D dans Studio, la dernière cible examinée reste visible quand le diagnostic prend le focus. L’état de l’extension ChatGPT est indépendant du moteur vocal. En recette, les traces sont dans `%LOCALAPPDATA%\MaDictee\MD-003a\Logs`. Le lancement ordinaire conserve `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`.

Pour une même opération éphémère, repérer `target/chat`, puis `target/verified`, `archive/verified`, `method/composer` et `readback`. Le refus `composer_unavailable` invite à cliquer dans le message. Après `lost`, retrouver la prise dans l’historique. Après `unknown` ou `mismatch`, contrôler le brouillon avant toute copie. La reconnexion ne relance rien. Aucune conversation ni donnée de navigation dans ces faits. [Deux pannes discrètes reproduites](../reports/MD-003a/incident.md).

## MD-003b · Liaison automatique

Pour cette version, la recette écrit sous `%LOCALAPPDATA%\MaDictee\MD-003b\Logs`. Les traces ordinaires restent sous `%LOCALAPPDATA%\McSkys\Logs\Ma-Dictee`. Ouvrir le diagnostic avec Ctrl+D ou les points du flottant.

| Événement | Ce qu’il établit |
|---|---|
| registration / verified | Manifeste et déclaration du compte relus. |
| registration / conflict ou mismatch | Autre déclaration ou relecture incohérente. Garder la dictée interne. |
| relay / verified | Échange aller-retour réussi. Aucune autorisation de dictée implicite. |
| relay / disconnected | Session perdue. Aucune ancienne prise ne peut être rejouée. |
| take / relay / pending | Préparation en cours, micro encore fermé. |
| take / target / verified | Champ et point d’insertion confirmés pour ce geste. |
| take / readback / verified | Effet attendu relu après stabilisation. |
| registration / removed ou kept | Clé retirée ou retrait non confirmé. Ne pas modifier le registre à la main. |

« Sans réponse » ne permet pas de déduire qu’une extension est absente. Revenir au champ du message, puis consulter **Premier usage dans ChatGPT** si nécessaire. [Cas de relecture contradictoire](../reports/MD-003b/incident.md).
