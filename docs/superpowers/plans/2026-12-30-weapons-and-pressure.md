# Weapons, chests and pressure

**Goal:** the only way to survive is to kill many of them, fast. Runs should also differ by what you carry.

## Approaches

1. **You get buried (picked).** Groups keep arriving whether or not the last ones are dead. Easy to read; a bad minute can snowball.
2. Health drains and kills refill it. More frantic, but it punishes exploring, lining up cuts and going for chests.

## Rules

- **Arrivals:** `Wave.Pack` monsters every `Wave.Every` seconds, from several sides. `Wave.Crowd` is only a ceiling that keeps the frame rate up. The swamp has about twice as many arrivals as before in the first minutes and about three times as many by the eighth. The town grows less.
- **Fury:** they walk faster and rest less between attacks with every minute. The warning before an attack is never shortened.
- **Frenzy:** a run of quick kills gives a few seconds of speed and a little health.
- **Two weapons at a time,** hammer and sword to begin with. The first level-up always offers a weapon and later ones sometimes do. Taking one asks which it replaces. Upgrades for weapons you do not carry are not offered.
- **Nothing runs dry:** guns reload and the scepter recharges by themselves, also while put away. Any weapon can finish a giant through the neck; bone still wants something blunt, a kick or a lot of lead.
- **Chests:** a few on the map, marked by a beam of light. 4% of ordinary kills and 25% of giants leave one. Walk up to open: teeth, healing, a free upgrade, or now and then a weapon.

## Tasks

- [x] 1. Arrivals, fury, frenzy
- [x] 2. A rack of any two weapons, and the six new ones
- [x] 3. Weapon cards and swapping, upgrades by what you carry
- [x] 4. Chests
- [x] 5. Interface: icons, ammunition, tips
- [x] 6. Tests, frame times with a full crowd, README

How hard it is, and how the new weapons feel to a person, has yet to be judged: tests only show that it all works.
