[English](README.md) | **Shqip**

<img src="logo.png" width="96" alt="">

# Superlight Pair

Lidh një Logitech PRO X Superlight (gjenerata e parë) me një dongle LIGHTSPEED `C547`, pa G HUB.

![Dritarja e programit](docs/board-sq.png)

Program jozyrtar. S'ka lidhje me Logitech.

## Përdorimi

1. Fute dongle-in dhe lidhe mausin me kabllo.
2. Mbylle G HUB nga ikona afër orës (Quit), nëse është i hapur.
3. Hape `Superlight-Pair.exe`, shtyp **LIDH** dhe përcilli hapat në ekran. Me tastierë punon me Tab dhe Enter.

Nëse dongle-i ka një maus të ruajtur, programi të pyet para se me e fshi. Fshirja s'kthehet mbrapsht: ai maus duhet me u lidhë prapë.

Butoni **English / Shqip** lart djathtas e ndërron gjuhën. Programi hapet në anglisht herën e parë dhe pastaj e mban mend zgjedhjen tënde.

## Kur ka më shumë se një

Dongle-at dalin majtas, mausat me kabllo djathtas. Kliko njërin nga secila listë; me tastierë përdor Tab dhe Space. Nëse ka vetëm një, zgjidhet vetë.

Për me e ditë cili dongle është cili, hiqe njërin nga PC-ja: zhduket nga lista.

## Me e hequr lidhjen

Shtyp **Hiqe lidhjen** dhe konfirmo. S'duhet kabllo, por G HUB duhet me qenë i mbyllur. Pas kësaj mausi punon vetëm me kabllo, derisa ta lidhësh prapë.

## Regjistri (log)

Programi shkruan `superlight-pair.log` pranë vetes: veprimet, gjendjen, mesazhet e dongle-it gjatë lidhjes dhe gabimet. Përmban numrat serikë të mausave dhe mbetet vetëm në këtë PC. Kur kalon 512 KB, fillon skedar të ri dhe e ruan një të vjetër (`.old`).

Dongle-i lexohet kur hapet programi, kur ndryshon diçka në USB, kur hapet ose mbyllet G HUB dhe gjatë veprimeve tua. Përndryshe programi s'e prek.

## Kufijtë

- Vetëm dongle `C547` dhe maus `C094`.
- Lidhja dhe heqja e lidhjes janë provu me një dongle dhe një maus të vërtetë. Disa dongle njëkohësisht janë provu vetëm me simulim.
- S'e ndryshon firmware-in.

## Ndërtimi

`build.ps1` e ndërton programin me kompajllerin që vjen me Windows dhe i nis testet.
