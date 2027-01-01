# Bölüm 31–40 — Volkan (tasarım ve uygulama)

Kural: yalnız mevcut mekanikler, her bölümde **3 tur (2 klon)**. Çevre: lav, yanardağ ve kaya (`BackdropBuilder` teması 3).

## Nasıl üretildi ve doğrulandı

- Düzenler `Assets/Editor/VolcanoLevelMaps.cs` içinde metin haritası olarak durur. Bir harita değişince: **Temporal Echo/Levels/Build Volcano Levels** → Export Level Layouts → `build_backdrops.py -- Level_N` → Build Backdrop Assets → **Place Volcano Backdrops**.
- Oyun kurallarını taklit eden bir çözücü her düzende bütün hamle sıralarını taradı: **hiçbir bölüm klonsuz veya tek klonla çözülmüyor** (adım aralığı 0,14 / 0,33 / 0,40 sn); hepsi iki klonla, 0,33 ve 0,40 sn adımla çözülüyor.
- Aşağıdaki çözümler gerçek oyunda `VolcanoLevelTests` ile oynanır.

Gösterim: `#` lav/kaya, `.` karo, `S` başlangıç, `E` çıkış, `a b c` plaka, `t` zamanlı anahtar, `l m` ışın hücresi, `r` kilit halkası, `k` kutu, `x` çöken karo, `1` ışınlayıcı. Büyük harf, o öğenin açtığı kapıdır. Çözümde harf bir adım, nokta bir vuruş (0,33 sn) beklemedir.

## Bölüm 31

**Öğeler:** 3 plaka, 3 kapı. Birinci klon iki plakayı sırayla tutar (önce geçiş, sonra çıkış kapısı için geri döner); ikinci klon içeride üçüncü plakada kalır.

```
###...#
...a.S#
b...###
.#####E
B#.###C
...###.
##.A.c.
```

- Tur 1: `AA...SAAA.WDDD`
- Tur 2: `..AASAAASS..SDDSDDD`
- Tur 3: `..AASAAASS.SDDSDDDDWWW`

## Bölüm 32

**Öğeler:** 2 plaka, ışınlayıcı, çöken karo. Bir klon ışınlayıcıdan geçip çöken karodan geri dönerek uzak plakaya ulaşır; diğeri başlangıca yakın plakayı tam zamanında tutar.

```
x1#####
####EA.
#1..##B
#.#..a.
..###.#
..b#...
.####S#
```

- Tur 1: `WWWAAWAAADSSSD`
- Tur 2: `.............WWW`
- Tur 3: `...........WWWDWWAA`

## Bölüm 33

**Öğeler:** 2 plaka, 2 çöken karo. Üç aktör de aynı çöken karolardan geçer. Karo ilk geçişten 1 sn sonra düştüğü için aktörler birbirine yakın yürümelidir; oyuncu en önde gider.

```
x..#E##
.#S#A#.
..##...
#x###..
#.###.#
#b.Ba.#
..##.##
```

- Tur 1: `WA...ASSDSSS`
- Tur 2: `....WAASSDS..SSDDD`
- Tur 3: `..WAASSDSSSDDDDWWWAWW`

## Bölüm 34

**Öğeler:** 2 plaka, zamanlı anahtar (2,5 sn). Anahtara iki kez basılır: önce bir klon için, sonra kalan iki aktör aynı pencereyi paylaşır ve farklı kapılara ayrılır.

```
#####a#
##....#
#####.#
...tB.#
T##.###
.##..#.
bAE#..S
```

- Tur 1: `AAWAWWAAASSS`
- Tur 2: `.......AAWAWWDDWWW`
- Tur 3: `.......AAWAWWAAASSSDD`

## Bölüm 35

**Öğeler:** Plaka, lazer, kutu, ışınlayıcı. Bir klon plakada, diğeri ışınlayıcı üzerinden ışına yürür. Kutuyu oyuncu iter.

```
EL.#.##
##.#1l#
...#A#.
#..#.a.
.k####.
#.###S.
1.###..
```

- Tur 1: `DW.......WA`
- Tur 2: `...DWWA...AWWDAD`
- Tur 3: `..DWWAAWWDWWWDWWWAA`

## Bölüm 36

**Öğeler:** 2 plaka, lazer, kutu. Birinci klon kutuyu iter ve iki plakayı sırayla tutar; ikincisi ışını keser, oyuncu aynı koridordan çıkışa iner.

```
..B..kb
#.###..
....#a.
.##l#..
###A#.#
###L#S.
###.E#.
```

- Tur 1: `WWWWDWAD.....SSA`
- Tur 2: `....WWWWWAAAASSDDS`
- Tur 3: `...WWWWWAAAASSDDSSSSD`

## Bölüm 37

**Öğeler:** Plaka, 2 lazer, 2 kutu. İki klonun her biri bir kutu iter. Birincisi önce bir ışını, sonra geri dönüp ötekini keser; ikincisi plakaya ulaşır.

```
#.#..##
#a#S###
#.#l##.
#k#k.m.
..M..#L
######.
###EA..
```

- Tur 1: `S.SDD..AAW`
- Tur 2: `..SSDSA..AAWWW`
- Tur 3: `......SSDDDSSSAAA`

## Bölüm 38

**Öğeler:** 3 halkalı kilit, plaka, ışınlayıcı. Üç aktör aynı anda üç halkada buluşur. Sonra ikinci klon plakaya döner ve son kapıyı açar.

```
#..A1E#
##R####
...r.r.
##..##.
#.#.##r
#.#.a.#
#1##..S
```

- Tur 1: `AWAAWWWDDDSS`
- Tur 2: `.....AWAAWWWSSSD`
- Tur 3: `...AWAAWWWDDAAAWWDDWSD`

## Bölüm 39

**Öğeler:** 2 halkalı kilit, lazer, zamanlı anahtar (2,5 sn), kutu, ışınlayıcı. Birinci klon ışını keser, anahtara gider ve yeniden ışına döner. Oyuncu halkaya gidip aynı yoldan geri gelir.

```
1.#r..1
####T#r
E#.#.##
R#t#.k#
.#.#..#
.lS#L##
##.....
```

- Tur 1: `A.....DWW....WS...SSA`
- Tur 2: `..SDDW.WWWWWDDDAS`
- Tur 3: `..SDDW.....WWWWWADSSSSSSAAWAAWWW`

## Bölüm 40

**Öğeler:** 2 halkalı kilit, plaka, lazer, kutu, ışınlayıcı. Final. Birinci klon kutuyu yoldan itip ışında kalır, ikinci klon ışınlayıcıyla halkaya gidip plakaya döner, oyuncu ikinci halkaya uğrayıp kutuyu kapıdan geçirir.

```
##.###.
...l##.
##.###.
.Rk.S#1
A#..a.#
E##L###
#rr1###
```

- Tur 1: `SAAWWWD`
- Tur 2: `......SASSWSA.A.DDWSWWD`
- Tur 3: `........SASSWSADWSWWWAAASS`

## Tekrar eden yanlış deneme

İkinci klonu kaydetmeden son turu oynamak: `TheLastTurnFailsWithOnlyTheFirstClone` on bölümün hepsinde bunun çıkışa ulaşmadığını doğrular.
