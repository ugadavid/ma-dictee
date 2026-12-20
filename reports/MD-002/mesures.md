# MD-002 · Banc français sur CPU

[Retour au rapport](../MD-002.md) · [Données d’entrée](../../tests/phrases.json) · [Commandes de reproduction](../../app/Dictée.md)

## Choix du modèle

Premier essai sans filtre de parole ni amorce lexicale, même voix et même CPU. Un processus neuf par modèle, le second a bénéficié du passage du premier. Les temps de chargement incluent les initialisations du processus et des bibliothèques nécessaires au modèle après démarrage du chronomètre. L’état des caches système n’a pas été forcé.

| Mesure | Base multilingue | Small multilingue Q5_1 |
|---|---:|---:|
| Poids en octets | 147 951 465 | 190 085 487 |
| Chargement observé au premier essai | 8 478 ms | 88 ms |
| Train, premier calcul | 674 ms | 2 381 ms |
| Train, second calcul | 647 ms | 2 344 ms |
| Calcul sur 34,55 s | 1 535 ms | 5 164 ms |
| Pic de mémoire résidente du processus | 395 Mio | 536 Mio |
| Erreurs lexicales sur le long | bus → but, jouera → joura | bus → but |
| « Stop annule » rapide | Sto-panule ! | Stop à nul. |
| Silence | … | … |
| Bruit | `*Musique*` | (Bruits de la vache) |

Les deux ont transcrit le train, le marché et Grenoble avec des mots corrects et une heure écrite en chiffres. Le gain de Small sur « jouera » coûte environ 3,6 fois le délai à chaud du train. Le choix de Base privilégie les prises courtes. Le test négatif a motivé l’ajout de Silero avant transcription. Une courte liste de vocabulaire français amorce aussi le décodeur. Elle ne contient pas d’ordre complet.

## Version livrée

Banc `--mesure base`, processus neuf, empreintes vérifiées, 220 ms de chargement puis 761 ms pour le premier train. Au second passage, 663 ms au mur et 2 688 ms de temps CPU cumulé sur quatre threads de calcul. Pic de mémoire résidente du processus de mesure de 417 Mio, hors WebView2. Sur 34,55 s, 1 894 ms au mur et 6 625 ms CPU, soit un temps de calcul d’environ 5,5 % de la durée audio. Chaque ligne représente un essai, sans garantie statistique. La VM peut exécuter d’autres tests en parallèle.

Hortense fr-FR a produit du PCM mono signé 16 bits à 16 kHz, sans lecture sur les haut-parleurs. Le banc transmet les échantillons au décodeur après conversion en flottants. Voici les sorties brutes sur ces seuls sons fictifs, avant interprétation. La colonne de droite donne le temps du filtre et du décodeur, sans la fabrication du WAV.

| Attendu | Sortie observée | Audio (s) | Calcul (ms) |
|---|---|---:|---:|
| Demain matin, le train pour Lyon partira à huit heures. | Demain matin, le train pour Lyon partira à 8h. | 4,15 | 761 / 663 |
| J’ai acheté trois pommes et une bouteille de lait au marché. | J'ai acheté trois pommes et une bouteille de lait au marché. | 3,94 | 721 |
| Les montagnes de Grenoble sont couvertes de neige. | Les montagnes de Grenoble sont couvertes de neige. | 3,59 | 672 |
| Coucou mon compagnon. | Coucou mon compagnon. | 2,16 | 643 |
| Stop efface mot. | Stop if I smoke. | 1,99 | 636 |
| Stop annule. (débit accéléré) | Stop annule. | 1,30 | 627 |
| Stop, efface le mot. | Stop et fasse le mot. | 2,48 | 634 |
| Stop, annule. | Stop annule. | 2,20 | 623 |
| Stop, reprise. | Stop reprise. | 2,50 | 757 |
| Stop, efface mot. | Stop, efface, mou. | 2,38 | 665 |
| Stop, efface le dernier mot. | Stop et face le dernier mot. | 2,87 | 646 |
| Stop, efface la ligne. | Stop et face la ligne. | 2,58 | 629 |
| Stop, efface la phrase. | Stop et face la phrase. | 2,80 | 702 |
| Stop, je réfléchis. | Stop, je réfléchis. | 2,58 | 649 |
| La voiture a marqué un stop au feu rouge. | La voiture a marqué un stop au feu rouge. | 3,39 | 805 |
| Bonjour virgule comment allez-vous point d’interrogation à la ligne merci point | Bonjour virgule comment allez vous point d'interrogation à la ligne merci point ? | 5,22 | 691 |
| Silence numérique | Vide | 3 | 7 |
| Bruit uniforme, graine 42, amplitude ±0,04 | Vide | 3 | 7 |
| Lecture longue ci-dessous | Deux substitutions | 34,55 | 1 894 |

**Lecture attendue**, avec des pauses ajoutées de 950 ms.

> Ce matin, le soleil se lève derrière les montagnes. Nous avons préparé nos sacs pour une longue promenade. Les enfants ont choisi le chemin qui traverse la forêt. Après le déjeuner, nous prendrons le bus pour rentrer à la maison. Je laisserai les clés sur la table de la cuisine. Demain, nous irons ensemble à la bibliothèque du quartier. Le soir, mon frère jouera du piano pour ses amis.

**Sortie réelle du moteur** avec les écarts en gras.

> Ce matin, le soleil se lève derrière les montagnes. Nous avons préparé nos sacs pour une longue promenade. Les enfants ont choisi le chemin qui traverse la forêt. Après le déjeuner, nous prendrons le **but** pour rentrer à la maison. Je laisserai les clés sur la table de la cuisine. Demain, nous irons ensemble à la bibliothèque du quartier. Le soir, mon frère **joura** du piano pour ses amis.

## Ce qui arrive dans le document

- Dans la vraie interface, le même « Stop annule » accéléré coupé à 900 ms, avec sa fin silencieuse retirée, a annulé l’alias en 643 ms après relâchement. Le tampon court est complété par des zéros pour le décodeur. Aucun seuil d’une seconde sur la durée du geste.
- Les trois formes « et face » sont prévues par la V13. Elles ont bien supprimé le dernier mot, la ligne et la phrase des documents fictifs. Les formes « et fasse », « mou » et « if I smoke » ne correspondent à aucun ordre. Elles risquent d’être insérées comme texte. Aucune approximation ne les transforme en effacement.
- Le mode dicté produit « Bonjour, comment allez vous ? » puis « merci. » sur la ligne suivante, sans le second point d’interrogation. Le trait d’union perdu par le moteur reste absent.
- Le silence et le bruit ont préservé une sélection inversée de cinq caractères. Cette épreuve ne couvre ni les voix de fond, ni la musique, ni toutes les conditions de pièce. Même une commande exacte peut venir d’une erreur de reconnaissance. Vérifier le texte et utiliser ↶ en cas de doute.
