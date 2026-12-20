#ifndef HARRAN_POPULATION_H
#define HARRAN_POPULATION_H
#include <stdint.h>
/* The retail game's dynamic crowd pattern tests two 4x4 cells against
   an inclusive threshold. A standard spawner at fill F retains roughly
   (F + 1)^2 / 256 positions. Let a stable subset use the full pattern.
   This increases the expected number of occupied positions, not the
   population cap. It cannot generate new locations or change enemy types. */
static uint32_t zone_rank(int32_t id) {
    uint32_t x = (uint32_t)id;
    x ^= x >> 16; x *= 0x7feb352du;
    x ^= x >> 15; x *= 0x846ca68bu;
    return x ^ (x >> 16);
}
static int extra_density(int32_t id, int fill, int people, int step) {
    if (people < 5 || people > 6 || step <= 0 || step > 30 || fill < 1 || fill > 14)
        return 0;
    int cells = (fill + 1) * (fill + 1);
    uint64_t numerator = (uint64_t)cells * step * (people - 4);
    uint64_t denominator = (uint64_t)(256 - cells) * 100u;
    return numerator >= denominator ||
        (uint64_t)zone_rank(id) * denominator < (numerator << 32);
}
typedef struct {
    int accepted, candidate;
    uint64_t since;
} Roster;

static void observe(Roster *r, int isHost, int humans, uint64_t now) {
    if (!isHost || humans < 5 || humans > 6) {
        r->accepted = r->candidate = 0;
        r->since = now;
        return;
    }
    if (r->candidate != humans) {
        r->candidate = humans;
        r->since = now;
    }
    if (humans < r->accepted || now - r->since >= 3000) r->accepted = humans;
}
typedef struct {
    int32_t id;
    char map;
    void *owner;
} Zone;

/* Only undo changes made to this instance. Never clear a preexisting opt-out.
   An address kept in the list is for identity comparison only, never dereferenced. */
static int apply_zone(Zone *z, void *box, unsigned char *useFull, int want) {
    if (z->owner && z->owner != box) z->owner = 0;
    if (*useFull > 1) return 0;
    if (want && !*useFull) {
        *useFull = 1; z->owner = box; return 1;
    }
    if (!want && z->owner == box) {
        *useFull = 0; z->owner = 0; return -1;
    }
    return 0;
}
#endif
