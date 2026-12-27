#!/usr/bin/env python3
"""Builds Buitenzorg OS's original 8-cartridge NES homebrew anthology under
assets/nes/ (NROM-128, mapper 0, 16 KiB PRG + 8 KiB CHR each, 100% original
6502 code and custom pixel art — no commercial copyrighted ROMs):

  KEBUN.NES   - Lebah Kebun (garden bee & flower collector, preserved for tests)
  LOMPAT.NES  - Super Lompat (Mario-inspired jump & coin/stomp platformer)
  KOMANDO.NES - Komando Rimba (Contra-inspired run-and-gun action shooter)
  TANK90.NES  - Tank 1990: Benteng Garuda (Battle City / Tank 1990 base defense)
  BALON.NES   - Panah Balon (Pooyan-inspired vertical elevator arrow shooter)
  BOMBA.NES   - Raja Bomba (Bomberman-inspired grid arena bomb blaster)
  MAKAN.NES   - Makan Titik (Pac-Man-inspired neon maze pellet chaser)
  NAGA.NES    - Naga Jalanan (Double Dragon-inspired 2.5D street brawler)

    python scripts/make-nes-rom.py
"""
import os
import sys

# ---- Two-pass 6502 assembler -------------------------------------------------

OPS = {
    'ADC': {'imm': 0x69, 'zp': 0x65, 'abs': 0x6D, 'zpx': 0x75, 'abx': 0x7D},
    'AND': {'imm': 0x29, 'zp': 0x25, 'abs': 0x2D, 'zpx': 0x35},
    'ASL': {'acc': 0x0A, 'zp': 0x06, 'zpx': 0x16},
    'BCC': {'rel': 0x90}, 'BCS': {'rel': 0xB0}, 'BEQ': {'rel': 0xF0}, 'BNE': {'rel': 0xD0},
    'BMI': {'rel': 0x30}, 'BPL': {'rel': 0x10},
    'BIT': {'abs': 0x2C, 'zp': 0x24},
    'CLC': {'imp': 0x18}, 'CLD': {'imp': 0xD8}, 'SEC': {'imp': 0x38}, 'SEI': {'imp': 0x78},
    'CMP': {'imm': 0xC9, 'zp': 0xC5, 'abs': 0xCD, 'zpx': 0xD5, 'abx': 0xDD},
    'CPX': {'imm': 0xE0, 'zp': 0xE4}, 'CPY': {'imm': 0xC0, 'zp': 0xC4},
    'DEC': {'zp': 0xC6, 'zpx': 0xD6, 'abs': 0xCE}, 'DEX': {'imp': 0xCA}, 'DEY': {'imp': 0x88},
    'EOR': {'imm': 0x49, 'zp': 0x45},
    'INC': {'zp': 0xE6, 'zpx': 0xF6, 'abs': 0xEE}, 'INX': {'imp': 0xE8}, 'INY': {'imp': 0xC8},
    'JMP': {'abs': 0x4C}, 'JSR': {'abs': 0x20}, 'RTS': {'imp': 0x60}, 'RTI': {'imp': 0x40},
    'LDA': {'imm': 0xA9, 'zp': 0xA5, 'abs': 0xAD, 'abx': 0xBD, 'aby': 0xB9, 'zpx': 0xB5, 'izy': 0xB1},
    'LDX': {'imm': 0xA2, 'zp': 0xA6, 'abs': 0xAE}, 'LDY': {'imm': 0xA0, 'zp': 0xA4, 'abs': 0xAC},
    'LSR': {'acc': 0x4A, 'zp': 0x46},
    'NOP': {'imp': 0xEA},
    'ORA': {'imm': 0x09, 'zp': 0x05},
    'PHA': {'imp': 0x48}, 'PLA': {'imp': 0x68}, 'TAX': {'imp': 0xAA}, 'TAY': {'imp': 0xA8},
    'TXA': {'imp': 0x8A}, 'TYA': {'imp': 0x98}, 'TXS': {'imp': 0x9A},
    'ROL': {'acc': 0x2A, 'zp': 0x26}, 'ROR': {'acc': 0x6A, 'zp': 0x66},
    'SBC': {'imm': 0xE9, 'zp': 0xE5, 'abs': 0xED, 'zpx': 0xF5},
    'STA': {'zp': 0x85, 'abs': 0x8D, 'abx': 0x9D, 'aby': 0x99, 'zpx': 0x95, 'izy': 0x91},
    'STX': {'zp': 0x86, 'abs': 0x8E}, 'STY': {'zp': 0x84, 'abs': 0x8C},
}
SIZE = {'imp': 1, 'acc': 1, 'imm': 2, 'zp': 2, 'zpx': 2, 'izy': 2, 'rel': 2, 'abs': 3, 'abx': 3, 'aby': 3}


def assemble(src, org=0xC000):
    lines = []
    for raw in src.splitlines():
        line = raw.split(';')[0].strip()
        if line:
            lines.append(line)
    labels = {}
    consts = {}

    def value(tok, pc, final):
        tok = tok.strip()
        lo = hi = False
        if tok.startswith('<'):
            lo, tok = True, tok[1:]
        elif tok.startswith('>'):
            hi, tok = True, tok[1:]
        if '+' in tok and not tok.startswith('$'):
            a, b = tok.split('+', 1)
            v = value(a, pc, final) + value(b, pc, final)
        elif tok.startswith('$'):
            v = int(tok[1:], 16)
        elif tok.startswith('%'):
            v = int(tok[1:], 2)
        elif tok.isdigit():
            v = int(tok)
        elif tok in consts:
            v = consts[tok]
        elif tok in labels:
            v = labels[tok]
        elif final:
            raise SystemExit('unknown symbol ' + tok)
        else:
            v = 0xFFFF
        if lo:
            v &= 0xFF
        if hi:
            v = (v >> 8) & 0xFF
        return v

    def mode_of(mn, arg, pc, final):
        if arg == '':
            return ('acc' if 'acc' in OPS[mn] and 'imp' not in OPS[mn] else 'imp'), None
        if arg == 'A':
            return 'acc', None
        if arg.startswith('#'):
            return 'imm', value(arg[1:], pc, final)
        if 'rel' in OPS[mn]:
            return 'rel', value(arg, pc, final)
        if arg.startswith('(') and arg.endswith('),Y'):
            return 'izy', value(arg[1:-3], pc, final)
        idx = None
        if arg.endswith(',X'):
            idx, arg = 'x', arg[:-2]
        elif arg.endswith(',Y'):
            idx, arg = 'y', arg[:-2]
        v = value(arg, pc, final)
        small = v < 0x100 and not arg.startswith('!')
        if idx == 'x':
            return ('zpx' if small and 'zpx' in OPS[mn] else 'abx'), v
        if idx == 'y':
            return 'aby', v
        return ('zp' if small and 'zp' in OPS[mn] else 'abs'), v

    for final in (False, True):
        pc = org
        out = bytearray()
        for line in lines:
            if line.endswith(':'):
                labels[line[:-1]] = pc
                continue
            if '=' in line and not line.startswith('.'):
                k, v = line.split('=')
                consts[k.strip()] = value(v, pc, True)
                continue
            if line.startswith('.db'):
                for t in line[3:].split(','):
                    out.append(value(t, pc, final) & 0xFF)
                    pc += 1
                continue
            if line.startswith('.dw'):
                for t in line[3:].split(','):
                    v = value(t, pc, final)
                    out += bytes([v & 0xFF, v >> 8 & 0xFF])
                    pc += 2
                continue
            if line.startswith('.pad'):
                target = value(line[4:], pc, True)
                assert target >= pc, f'pad target ${target:04X} < pc ${pc:04X}'
                out += bytes(target - pc)
                pc = target
                continue
            parts = line.split(None, 1)
            mn = parts[0].upper()
            arg = parts[1].replace(' ', '') if len(parts) > 1 else ''
            if mn not in OPS:
                raise SystemExit('unknown instruction ' + line)
            m, v = mode_of(mn, arg, pc, final)
            if m not in OPS[mn]:
                raise SystemExit('mode %s not available for %s' % (m, line))
            out.append(OPS[mn][m])
            if m == 'rel':
                d = v - (pc + 2)
                if final and not -128 <= d <= 127:
                    raise SystemExit(f'branch out of range ({d}): {line}')
                out.append(d & 0xFF)
            elif SIZE[m] == 2:
                out.append(v & 0xFF)
            elif SIZE[m] == 3:
                out += bytes([v & 0xFF, v >> 8 & 0xFF])
            pc += SIZE[m]
    return bytes(out), labels


def tile(rows):
    """8 strings of 8 chars '0'..'3' -> 16 bytes of 2bpp NES CHR."""
    lo = bytearray()
    hi = bytearray()
    for r in rows:
        a = b = 0
        for ch in r:
            c = int(ch)
            a = a << 1 | (c & 1)
            b = b << 1 | (c >> 1)
        lo.append(a)
        hi.append(b)
    return bytes(lo + hi)


def make_chr(tile_map):
    blank = ['00000000'] * 8
    t = [blank] * 256
    for idx, rows in tile_map.items():
        t[idx] = rows
    data = b''.join(tile(r) for r in t) + bytes(4096)
    assert len(data) == 8192
    return data


def pack_ines(prg_src, chr_bytes):
    prg, labels = assemble(prg_src, 0xC000)
    assert len(prg) == 0x4000, len(prg)
    header = b'NES\x1a' + bytes([1, 1, 0x00, 0x00]) + bytes(8)
    return header + prg + chr_bytes, labels


# ---- Shared pixel-art tiles --------------------------------------------------

DIGITS = {
    0: ['00333000', '03000300', '03000300', '03000300', '03000300', '03000300', '00333000', '00000000'],
    1: ['00030000', '00330000', '00030000', '00030000', '00030000', '00030000', '00333000', '00000000'],
    2: ['00333000', '03000300', '00000300', '00003000', '00030000', '00300000', '03333300', '00000000'],
    3: ['00333000', '03000300', '00000300', '00033000', '00000300', '03000300', '00333000', '00000000'],
    4: ['00003000', '00033000', '00303000', '03003000', '03333300', '00003000', '00003000', '00000000'],
    5: ['03333300', '03000000', '03333000', '00000300', '00000300', '03000300', '00333000', '00000000'],
    6: ['00333000', '03000000', '03000000', '03333000', '03000300', '03000300', '00333000', '00000000'],
    7: ['03333300', '00000300', '00003000', '00030000', '00030000', '00030000', '00030000', '00000000'],
    8: ['00333000', '03000300', '03000300', '00333000', '03000300', '03000300', '00333000', '00000000'],
    9: ['00333000', '03000300', '03000300', '00333300', '00000300', '03000300', '00333000', '00000000'],
}

BRICK = ['11110111', '12210121', '12210121', '00000000', '10111101', '10122101', '10122101', '00000000']
STONE = ['33333332', '31111112', '31222212', '31222212', '31222212', '31222212', '31111112', '22222222']
GRASS = ['11111111', '11121111', '11111111', '11111112', '11111111', '12111111', '11111111', '11111111']
QBLOCK = ['33333333', '31111113', '31033313', '31111313', '31133113', '31111113', '31131113', '33333333']
CLOUD = ['00033300', '00333330', '03333333', '33333333', '03333330', '00000000', '00000000', '00000000']
GROUND = ['11111111', '21121121', '22222222', '21222122', '22222222', '22122212', '22222222', '22222222']
PELLET = ['00000000', '00000000', '00033000', '00333300', '00333300', '00033000', '00000000', '00000000']
WALL_BLUE = ['00000000', '01111110', '01222210', '01200210', '01200210', '01222210', '01111110', '00000000']
EAGLE = ['00300300', '03333330', '33233233', '33333333', '03311330', '00333300', '03033030', '30000003']

HERO_JUMP = ['00111100', '01111110', '02323200', '02222200', '00131000', '01131100', '00200200', '02200220']
COIN = ['00333000', '03222300', '03232300', '03232300', '03232300', '03222300', '00333000', '00000000']
GOOMBA = ['00111100', '01111110', '11311311', '11211211', '01111110', '00222200', '02200220', '22000022']
SOLDIER = ['00111000', '01333100', '00222000', '01111333', '00111000', '00202000', '02202200', '00000000']
BULLET = ['00000000', '00000000', '00333300', '03333330', '00333300', '00000000', '00000000', '00000000']
TANK_U = ['11030011', '11030011', '11131111', '12131211', '12111211', '12222211', '11111111', '11000011']
TANK_D = ['11000011', '11111111', '12222211', '12111211', '12131211', '11131111', '11030011', '11030011']
TANK_L = ['11111110', '12222110', '00111210', '33331210', '00111210', '12222110', '11111110', '00000000']
TANK_R = ['01111111', '01122221', '01211100', '01213333', '01211100', '01122221', '01111111', '00000000']
BASKET = ['00033000', '00300300', '01111110', '01233210', '33111110', '01111110', '02222220', '00222200']
BALLOON = ['00111100', '01133110', '01111110', '00111100', '00020000', '00222000', '02232200', '00202000']
ARROW = ['00000000', '00300000', '03333330', '33333333', '03333330', '00300000', '00000000', '00000000']
BOMBER = ['00333300', '03333330', '03211230', '00333300', '01133110', '00111100', '00200200', '02200220']
BOMB = ['00003300', '00020000', '00111100', '01131110', '01111110', '01111110', '00111100', '00000000']
BLAST = ['00300300', '03233230', '32133123', '03333330', '03333330', '32133123', '03233230', '00300300']
PACMAN = ['00333300', '03333330', '33330000', '33300000', '33300000', '33330000', '03333330', '00333300']
GHOST = ['00111100', '01111110', '11321321', '11331331', '11111111', '11111111', '11011011', '10011001']
FIGHTER = ['00222000', '02333200', '00111000', '01111133', '00111000', '00101000', '02200220', '00000000']
THUG = ['00111000', '01222100', '00111000', '33111110', '00111000', '00202000', '02200220', '00000000']

# ---- 1. KEBUN.NES ("Lebah Kebun") — kept 100% compatible with MNes SelfTest --

KEBUN_ASM = r'''
PPUCTRL = $2000
PPUMASK = $2001
PPUSTATUS = $2002
OAMADDR = $2003
PPUSCROLL = $2005
PPUADDR = $2006
PPUDATA = $2007
OAMDMA = $4014
JOY1 = $4016

frame = $00
buttons = $01
beex = $02
beey = $03
flx = $04
fly = $05
ones = $06
tens = $07
dirty = $08
seed = $09
row = $0A
col = $0B
tmp = $0C
catches = $0D
ptr = $0E

reset:
    SEI
    CLD
    LDX #$40
    STX $4017
    LDX #$FF
    TXS
    INX
    STX PPUCTRL
    STX PPUMASK
    STX $4010
vb1:
    BIT PPUSTATUS
    BPL vb1
    LDA #0
    TAX
clear:
    STA $0000,X
    STA $0300,X
    STA $0400,X
    STA $0500,X
    STA $0600,X
    STA $0700,X
    INX
    BNE clear
    LDA #$FF
hide:
    STA $0200,X
    INX
    BNE hide
vb2:
    BIT PPUSTATUS
    BPL vb2

    LDA PPUSTATUS
    LDA #$3F
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDX #0
pal:
    LDA palettes,X
    STA PPUDATA
    INX
    CPX #32
    BNE pal

    LDA #$20
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDA #0
    STA row
rowloop:
    LDA #0
    STA col
colloop:
    LDA row
    CMP #4
    BCS ground
    LDA #0
    JMP put
ground:
    LDA row
    ASL A
    ADC row
    ADC col
    AND #7
    BNE grass
    LDA #2
    JMP put
grass:
    LDA #1
put:
    STA PPUDATA
    INC col
    LDA col
    CMP #32
    BNE colloop
    INC row
    LDA row
    CMP #30
    BNE rowloop
    LDX #64
    LDA #0
attr:
    STA PPUDATA
    DEX
    BNE attr

    LDA #100
    STA beex
    LDA #120
    STA beey
    LDA #140
    STA flx
    LDA #120
    STA fly
    LDA #$5A
    STA seed
    LDA #1
    STA dirty
    STA $4015
    LDA #$80
    STA PPUCTRL
    LDA #$1E
    STA PPUMASK

main:
    LDA frame
wait:
    CMP frame
    BEQ wait
    JSR readpad
    JSR move
    JSR catch
    JSR sprites
    JMP main

readpad:
    LDA #1
    STA JOY1
    LDA #0
    STA JOY1
    LDX #8
rp:
    LDA JOY1
    LSR A
    ROL buttons
    DEX
    BNE rp
    RTS

move:
    LDA buttons
    AND #%00000001
    BEQ noright
    LDA beex
    CMP #240
    BCS noright
    INC beex
noright:
    LDA buttons
    AND #%00000010
    BEQ noleft
    LDA beex
    CMP #9
    BCC noleft
    DEC beex
noleft:
    LDA buttons
    AND #%00000100
    BEQ nodown
    LDA beey
    CMP #216
    BCS nodown
    INC beey
nodown:
    LDA buttons
    AND #%00001000
    BEQ noup
    LDA beey
    CMP #41
    BCC noup
    DEC beey
noup:
    RTS

catch:
    LDA beex
    SEC
    SBC flx
    BCS cx
    EOR #$FF
    CLC
    ADC #1
cx:
    CMP #10
    BCS nocatch
    LDA beey
    SEC
    SBC fly
    BCS cy
    EOR #$FF
    CLC
    ADC #1
cy:
    CMP #10
    BCS nocatch
    INC catches
    INC ones
    LDA ones
    CMP #10
    BNE scored
    LDA #0
    STA ones
    INC tens
    LDA tens
    CMP #10
    BNE scored
    LDA #0
    STA tens
scored:
    LDA #1
    STA dirty
    LDA #%10011111
    STA $4000
    LDA #0
    STA $4001
    LDA #$A9
    STA $4002
    LDA #%00000000
    STA $4003
    JSR random
    AND #$BF
    CLC
    ADC #24
    STA flx
    JSR random
    AND #$7F
    CLC
    ADC #64
    STA fly
nocatch:
    RTS

random:
    LDA seed
    ASL A
    BCC nofb
    EOR #$1D
nofb:
    STA seed
    RTS

sprites:
    LDA beey
    SEC
    SBC #1
    STA $0200
    LDA #$20
    STA $0201
    LDA #0
    STA $0202
    LDA beex
    STA $0203
    LDA fly
    SEC
    SBC #1
    STA $0204
    LDA #$21
    STA $0205
    LDA #1
    STA $0206
    LDA flx
    STA $0207
    RTS

nmi:
    PHA
    TXA
    PHA
    LDA #0
    STA OAMADDR
    LDA #$02
    STA OAMDMA
    LDA dirty
    BEQ noscore
    LDA PPUSTATUS
    LDA #$20
    STA PPUADDR
    LDA #$42
    STA PPUADDR
    LDA tens
    CLC
    ADC #$10
    STA PPUDATA
    LDA ones
    CLC
    ADC #$10
    STA PPUDATA
    LDA #0
    STA dirty
noscore:
    LDA #0
    STA PPUSCROLL
    STA PPUSCROLL
    LDA #$80
    STA PPUCTRL
    INC frame
    PLA
    TAX
    PLA
irq:
    RTI

palettes:
    .db $21,$1A,$25,$28, $21,$1A,$25,$28, $21,$1A,$25,$28, $21,$1A,$25,$28
    .db $21,$28,$0F,$30, $21,$16,$28,$1A, $21,$28,$0F,$30, $21,$28,$0F,$30

    .pad $FFFA
    .dw nmi, reset, irq
'''

FLOWER_BG = ['11222111', '12232211', '12333211', '11232211', '11222111', '11111111', '11101111', '11111111']
BEE_SP = ['00033000', '03303300', '33333330', '12121210', '21212120', '12121210', '01212100', '00000000']
BLOOM_SP = ['00010000', '01121100', '11232110', '01121100', '00131000', '00030000', '00333000', '00030000']


# ---- Common Arcade Engine Header & NMI for games 2..8 ------------------------

COMMON_HEADER = r'''
PPUCTRL = $2000
PPUMASK = $2001
PPUSTATUS = $2002
OAMADDR = $2003
PPUSCROLL = $2005
PPUADDR = $2006
PPUDATA = $2007
OAMDMA = $4014
JOY1 = $4016

frame = $00
buttons = $01
prevbtn = $02
px = $03
py = $04
pvx = $05
pvy = $06
pdir = $07
ones = $08
tens = $09
hund = $0A
dirty = $0B
seed = $0C
row = $0D
col = $0E
tmp = $0F
tmp2 = $10
state = $11
bx = $12
by = $13
bdir = $14
bact = $15
e1x = $16
e1y = $17
e1d = $18
e2x = $19
e2y = $1A
e2d = $1B
cx = $1C
cy = $1D
timer = $1E
cd = $1F
b2x = $20
b2y = $21
b2a = $22
e3x = $23
e3y = $24
e3d = $25
lives = $26

reset:
    SEI
    CLD
    LDX #$40
    STX $4017
    LDX #$FF
    TXS
    INX
    STX PPUCTRL
    STX PPUMASK
    STX $4010
vb1:
    BIT PPUSTATUS
    BPL vb1
    LDA #0
    TAX
clear:
    STA $0000,X
    STA $0300,X
    STA $0400,X
    STA $0500,X
    STA $0600,X
    STA $0700,X
    INX
    BNE clear
    LDA #$FF
hide:
    STA $0200,X
    INX
    BNE hide
vb2:
    BIT PPUSTATUS
    BPL vb2
    LDA PPUSTATUS
    LDA #$3F
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDX #0
pal:
    LDA palettes,X
    STA PPUDATA
    INX
    CPX #32
    BNE pal
    JSR draw_bg
    LDA #$09        ; pulse 1 + noise enabled
    STA $4015
    LDA #$6B
    STA seed
    LDA #3
    STA lives
    JSR init_game
    LDA #1
    STA dirty
    LDA #$80
    STA PPUCTRL
    LDA #$1E
    STA PPUMASK

main:
    LDA frame
wait:
    CMP frame
    BEQ wait
    JSR readpad
    JSR tick_game
    JSR draw_sprites
    JMP main

readpad:
    LDA buttons
    STA prevbtn
    LDA #1
    STA JOY1
    LDA #0
    STA JOY1
    LDX #8
rp:
    LDA JOY1
    LSR A
    ROL buttons
    DEX
    BNE rp
    RTS

add_score:
    INC ones
    LDA ones
    CMP #10
    BNE as_done
    LDA #0
    STA ones
    INC tens
    LDA tens
    CMP #10
    BNE as_done
    LDA #0
    STA tens
    INC hund
    LDA hund
    CMP #10
    BNE as_done
    LDA #0
    STA hund
as_done:
    LDA #1
    STA dirty
    RTS

sfx_high:
    LDA #%10011111
    STA $4000
    LDA #0
    STA $4001
    LDA #$78
    STA $4002
    LDA #$00
    STA $4003
    RTS

sfx_mid:
    LDA #%10011100
    STA $4000
    LDA #0
    STA $4001
    LDA #$D0
    STA $4002
    LDA #$00
    STA $4003
    RTS

sfx_boom:
    LDA #%00011111
    STA $400C
    LDA #$0A
    STA $400E
    LDA #$18
    STA $400F
    RTS

random:
    LDA seed
    ASL A
    BCC r_nofb
    EOR #$1D
r_nofb:
    STA seed
    RTS

nmi:
    PHA
    TXA
    PHA
    LDA #0
    STA OAMADDR
    LDA #$02
    STA OAMDMA
    LDA dirty
    BEQ nmi_done
    LDA PPUSTATUS
    LDA #$20
    STA PPUADDR
    LDA #$42
    STA PPUADDR
    LDA hund
    CLC
    ADC #$10
    STA PPUDATA
    LDA tens
    CLC
    ADC #$10
    STA PPUDATA
    LDA ones
    CLC
    ADC #$10
    STA PPUDATA
    LDA #0
    STA dirty
nmi_done:
    LDA #0
    STA PPUSCROLL
    STA PPUSCROLL
    LDA #$80
    STA PPUCTRL
    INC frame
    PLA
    TAX
    PLA
irq:
    RTI
'''


# ---- 2. LOMPAT.NES ("Super Lompat" — Mario-inspired platformer) --------------

LOMPAT_ASM = COMMON_HEADER + r'''
draw_bg:
    LDA #$20
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDA #0
    STA row
l_r:
    LDA #0
    STA col
l_c:
    LDA row
    CMP #25
    BCS l_ground
    CMP #19
    BNE l_chk2
    LDA col
    CMP #8
    BCC l_sky
    CMP #16
    BCC l_qblk
    JMP l_sky
l_chk2:
    CMP #14
    BNE l_chkcloud
    LDA col
    CMP #18
    BCC l_sky
    CMP #25
    BCC l_brick
    JMP l_sky
l_chkcloud:
    CMP #6
    BNE l_sky
    LDA col
    AND #7
    CMP #3
    BEQ l_cloud
    JMP l_sky
l_ground:
    LDA #1
    JMP l_put
l_brick:
    LDA #2
    JMP l_put
l_qblk:
    LDA #3
    JMP l_put
l_cloud:
    LDA #4
    JMP l_put
l_sky:
    LDA #0
l_put:
    STA PPUDATA
    INC col
    LDA col
    CMP #32
    BNE l_c
    INC row
    LDA row
    CMP #30
    BNE l_r
    LDX #64
    LDA #0
l_at:
    STA PPUDATA
    DEX
    BNE l_at
    RTS

init_game:
    LDA #40
    STA px
    LDA #192
    STA py
    LDA #0
    STA pvy
    LDA #180
    STA e1x
    LDA #192
    STA e1y
    LDA #$FF
    STA e1d
    LDA #120
    STA cx
    LDA #136
    STA cy
    RTS

tick_game:
    ; Horizontal movement
    LDA buttons
    AND #1
    BEQ l_noR
    LDA px
    CMP #240
    BCS l_noR
    INC px
    INC px
l_noR:
    LDA buttons
    AND #2
    BEQ l_noL
    LDA px
    CMP #10
    BCC l_noL
    DEC px
    DEC px
l_noL:
    ; Jump on A (bit 7) if standing on ground or platform
    LDA buttons
    AND #$80
    BEQ l_noJ
    LDA prevbtn
    AND #$80
    BNE l_noJ
    LDA pvy
    BNE l_noJ
    LDA #$FA        ; -6 upward velocity
    STA pvy
    JSR sfx_high
l_noJ:
    ; Apply gravity every 2 frames
    LDA frame
    AND #1
    BNE l_moveY
    LDA pvy
    CMP #6
    BEQ l_moveY
    INC pvy
l_moveY:
    LDA py
    CLC
    ADC pvy
    STA py
    ; Platform 1 landing (y=144, x=60..128)
    LDA pvy
    BMI l_chkFloor
    LDA py
    CMP #142
    BCC l_chkP2
    CMP #152
    BCS l_chkP2
    LDA px
    CMP #58
    BCC l_chkP2
    CMP #128
    BCS l_chkP2
    LDA #144
    STA py
    LDA #0
    STA pvy
    JMP l_enemy
l_chkP2:
    ; Platform 2 landing (y=104, x=140..202)
    LDA py
    CMP #102
    BCC l_chkFloor
    CMP #112
    BCS l_chkFloor
    LDA px
    CMP #138
    BCC l_chkFloor
    CMP #202
    BCS l_chkFloor
    LDA #104
    STA py
    LDA #0
    STA pvy
    JMP l_enemy
l_chkFloor:
    LDA py
    CMP #192
    BCC l_enemy
    LDA #192
    STA py
    LDA #0
    STA pvy

l_enemy:
    ; Patrol beetle on ground
    LDA frame
    AND #1
    BNE l_col
    LDA e1x
    CLC
    ADC e1d
    STA e1x
    CMP #24
    BCC l_eflip
    CMP #232
    BCC l_col
l_eflip:
    LDA e1d
    EOR #$FF
    CLC
    ADC #1
    STA e1d

l_col:
    ; Coin collect check
    LDA px
    SEC
    SBC cx
    BCS l_cxp
    EOR #$FF
    CLC
    ADC #1
l_cxp:
    CMP #10
    BCS l_ecoll
    LDA py
    SEC
    SBC cy
    BCS l_cyp
    EOR #$FF
    CLC
    ADC #1
l_cyp:
    CMP #10
    BCS l_ecoll
    JSR add_score
    JSR sfx_high
    JSR random
    AND #$7F
    CLC
    ADC #56
    STA cx
    JSR random
    AND #$3F
    CLC
    ADC #96
    STA cy

l_ecoll:
    ; Beetle stomp or hurt
    LDA px
    SEC
    SBC e1x
    BCS l_exp
    EOR #$FF
    CLC
    ADC #1
l_exp:
    CMP #9
    BCS l_done
    LDA py
    SEC
    SBC e1y
    BCS l_eyp
    EOR #$FF
    CLC
    ADC #1
l_eyp:
    CMP #9
    BCS l_done
    LDA pvy
    BEQ l_hurt
    BMI l_hurt
    ; Stomp!
    LDA #$FC
    STA pvy
    JSR add_score
    JSR sfx_boom
    LDA #220
    STA e1x
    JMP l_done
l_hurt:
    JSR sfx_mid
    LDA #32
    STA px
    LDA #192
    STA py
l_done:
    RTS

draw_sprites:
    ; 0: Hero, 1: Coin, 2: Beetle
    LDA py
    STA $0200
    LDA #$20
    STA $0201
    LDA #0
    STA $0202
    LDA px
    STA $0203

    LDA cy
    STA $0204
    LDA #$21
    STA $0205
    LDA #1
    STA $0206
    LDA cx
    STA $0207

    LDA e1y
    STA $0208
    LDA #$22
    STA $0209
    LDA #2
    STA $020A
    LDA e1x
    STA $020B
    RTS

palettes:
    .db $21,$1A,$27,$30, $21,$16,$27,$38, $21,$1A,$27,$30, $21,$1A,$27,$30
    .db $21,$16,$27,$30, $21,$28,$38,$27, $21,$07,$17,$30, $21,$16,$27,$30

    .pad $FFFA
    .dw nmi, reset, irq
'''

# ---- 3. KOMANDO.NES ("Komando Rimba" — Contra-inspired run-and-gun) ----------

KOMANDO_ASM = COMMON_HEADER + r'''
draw_bg:
    LDA #$20
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDA #0
    STA row
k_r:
    LDA #0
    STA col
k_c:
    LDA row
    CMP #24
    BCS k_bridge
    CMP #17
    BNE k_sky
    LDA col
    CMP #6
    BCC k_sky
    CMP #24
    BCS k_sky
    LDA #2
    JMP k_put
k_bridge:
    LDA #1
    JMP k_put
k_sky:
    LDA #0
k_put:
    STA PPUDATA
    INC col
    LDA col
    CMP #32
    BNE k_c
    INC row
    LDA row
    CMP #30
    BNE k_r
    LDX #64
    LDA #0
k_at:
    STA PPUDATA
    DEX
    BNE k_at
    RTS

init_game:
    LDA #36
    STA px
    LDA #184
    STA py
    LDA #1
    STA pdir
    LDA #220
    STA e1x
    LDA #184
    STA e1y
    LDA #180
    STA e2x
    LDA #128
    STA e2y
    RTS

tick_game:
    LDA buttons
    AND #1
    BEQ k_noR
    LDA #1
    STA pdir
    LDA px
    CMP #232
    BCS k_noR
    INC px
    INC px
k_noR:
    LDA buttons
    AND #2
    BEQ k_noL
    LDA #0
    STA pdir
    LDA px
    CMP #12
    BCC k_noL
    DEC px
    DEC px
k_noL:
    ; Jump A
    LDA buttons
    AND #$80
    BEQ k_noJ
    LDA prevbtn
    AND #$80
    BNE k_noJ
    LDA pvy
    BNE k_noJ
    LDA #$FA
    STA pvy
    JSR sfx_mid
k_noJ:
    ; Shoot B (bit 6)
    LDA cd
    BEQ k_chkFire
    DEC cd
    JMP k_grav
k_chkFire:
    LDA buttons
    AND #$40
    BEQ k_grav
    LDA bact
    BNE k_grav
    LDA #1
    STA bact
    LDA px
    STA bx
    LDA py
    STA by
    LDA pdir
    STA bdir
    LDA #10
    STA cd
    JSR sfx_high
k_grav:
    LDA frame
    AND #1
    BNE k_my
    LDA pvy
    CMP #6
    BEQ k_my
    INC pvy
k_my:
    LDA py
    CLC
    ADC pvy
    STA py
    LDA pvy
    BMI k_flr
    LDA py
    CMP #126
    BCC k_flr
    CMP #136
    BCS k_flr
    LDA px
    CMP #44
    BCC k_flr
    CMP #192
    BCS k_flr
    LDA #128
    STA py
    LDA #0
    STA pvy
    JMP k_bul
k_flr:
    LDA py
    CMP #184
    BCC k_bul
    LDA #184
    STA py
    LDA #0
    STA pvy

k_bul:
    LDA bact
    BEQ k_en
    LDA bdir
    BEQ k_bl
    LDA bx
    CLC
    ADC #4
    STA bx
    CMP #248
    BCC k_en
    LDA #0
    STA bact
    JMP k_en
k_bl:
    LDA bx
    SEC
    SBC #4
    STA bx
    CMP #8
    BCS k_en
    LDA #0
    STA bact

k_en:
    ; Move two jungle troopers left
    DEC e1x
    LDA e1x
    CMP #10
    BCS k_e2
    LDA #240
    STA e1x
k_e2:
    LDA frame
    AND #1
    BNE k_hit
    DEC e2x
    LDA e2x
    CMP #48
    BCS k_hit
    LDA #190
    STA e2x

k_hit:
    ; Bullet vs enemy 1
    LDA bact
    BEQ k_pcol
    LDA bx
    SEC
    SBC e1x
    BCS k_h1x
    EOR #$FF
    CLC
    ADC #1
k_h1x:
    CMP #10
    BCS k_hit2
    LDA by
    SEC
    SBC e1y
    BCS k_h1y
    EOR #$FF
    CLC
    ADC #1
k_h1y:
    CMP #10
    BCS k_hit2
    LDA #0
    STA bact
    LDA #244
    STA e1x
    JSR add_score
    JSR sfx_boom
    JMP k_pcol
k_hit2:
    LDA bx
    SEC
    SBC e2x
    BCS k_h2x
    EOR #$FF
    CLC
    ADC #1
k_h2x:
    CMP #10
    BCS k_pcol
    LDA by
    SEC
    SBC e2y
    BCS k_h2y
    EOR #$FF
    CLC
    ADC #1
k_h2y:
    CMP #10
    BCS k_pcol
    LDA #0
    STA bact
    LDA #190
    STA e2x
    JSR add_score
    JSR sfx_boom

k_pcol:
    ; Player hit reset
    LDA px
    SEC
    SBC e1x
    BCS k_pxp
    EOR #$FF
    CLC
    ADC #1
k_pxp:
    CMP #8
    BCS k_done
    LDA py
    SEC
    SBC e1y
    BCS k_pyp
    EOR #$FF
    CLC
    ADC #1
k_pyp:
    CMP #8
    BCS k_done
    JSR sfx_mid
    LDA #24
    STA px
    LDA #236
    STA e1x
k_done:
    RTS

draw_sprites:
    ; 0: Commando, 1: Bullet, 2: Enemy1, 3: Enemy2
    LDA py
    STA $0200
    LDA #$20
    STA $0201
    LDA #0
    STA $0202
    LDA px
    STA $0203

    LDA bact
    BEQ k_hideB
    LDA by
    STA $0204
    LDA #$21
    STA $0205
    LDA #1
    STA $0206
    LDA bx
    STA $0207
    JMP k_de
k_hideB:
    LDA #$FF
    STA $0204
k_de:
    LDA e1y
    STA $0208
    LDA #$22
    STA $0209
    LDA #2
    STA $020A
    LDA e1x
    STA $020B

    LDA e2y
    STA $020C
    LDA #$22
    STA $020D
    LDA #2
    STA $020E
    LDA e2x
    STA $020F
    RTS

palettes:
    .db $0F,$1A,$2A,$30, $0F,$07,$17,$27, $0F,$1A,$2A,$30, $0F,$1A,$2A,$30
    .db $0F,$12,$27,$30, $0F,$28,$38,$30, $0F,$16,$26,$30, $0F,$1A,$2A,$30

    .pad $FFFA
    .dw nmi, reset, irq
'''

# ---- 4. TANK90.NES ("Tank 1990: Benteng Garuda" — Battle City defense) -------

TANK90_ASM = COMMON_HEADER + r'''
draw_bg:
    LDA #$20
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDA #0
    STA row
t_r:
    LDA #0
    STA col
t_c:
    ; Steel borders on edges
    LDA row
    CMP #2
    BCC t_sky
    CMP #3
    BEQ t_steel
    CMP #28
    BCS t_steel
    LDA col
    CMP #1
    BCC t_steel
    CMP #31
    BCS t_steel
    ; Eagle/Garuda base at row 26 col 15..16
    LDA row
    CMP #26
    BNE t_chkfort
    LDA col
    CMP #15
    BEQ t_eagle
    CMP #16
    BEQ t_eagle
t_chkfort:
    ; Brick fort around eagle
    LDA row
    CMP #25
    BNE t_chkmid
    LDA col
    CMP #14
    BCC t_sky
    CMP #18
    BCC t_brick
t_chkmid:
    ; Symmetrical brick pillars in midfield
    LDA row
    CMP #10
    BCC t_sky
    CMP #18
    BCS t_sky
    LDA col
    AND #7
    CMP #3
    BEQ t_brick
    CMP #4
    BEQ t_brick
    JMP t_sky
t_steel:
    LDA #1
    JMP t_put
t_brick:
    LDA #2
    JMP t_put
t_eagle:
    LDA #3
    JMP t_put
t_sky:
    LDA #0
t_put:
    STA PPUDATA
    INC col
    LDA col
    CMP #32
    BNE t_c
    INC row
    LDA row
    CMP #30
    BNE t_r
    LDX #64
    LDA #0
t_at:
    STA PPUDATA
    DEX
    BNE t_at
    RTS

init_game:
    LDA #104
    STA px
    LDA #196
    STA py
    LDA #0          ; 0=up 1=right 2=down 3=left
    STA pdir
    LDA #40
    STA e1x
    LDA #40
    STA e1y
    LDA #1
    STA e1d
    LDA #200
    STA e2x
    LDA #40
    STA e2y
    LDA #3
    STA e2d
    RTS

tick_game:
    ; 4-way tank movement
    LDA buttons
    AND #8          ; Up
    BEQ t_noU
    LDA #0
    STA pdir
    LDA py
    CMP #36
    BCC t_fire
    DEC py
    JMP t_fire
t_noU:
    LDA buttons
    AND #4          ; Down
    BEQ t_noD
    LDA #2
    STA pdir
    LDA py
    CMP #210
    BCS t_fire
    INC py
    JMP t_fire
t_noD:
    LDA buttons
    AND #2          ; Left
    BEQ t_noL
    LDA #3
    STA pdir
    LDA px
    CMP #14
    BCC t_fire
    DEC px
    JMP t_fire
t_noL:
    LDA buttons
    AND #1          ; Right
    BEQ t_fire
    LDA #1
    STA pdir
    LDA px
    CMP #236
    BCS t_fire
    INC px

t_fire:
    LDA buttons
    AND #$C0        ; A or B fires
    BEQ t_bul
    LDA bact
    BNE t_bul
    LDA #1
    STA bact
    LDA px
    STA bx
    LDA py
    STA by
    LDA pdir
    STA bdir
    JSR sfx_high

t_bul:
    LDA bact
    BEQ t_en
    LDA bdir
    CMP #0
    BEQ t_bu
    CMP #1
    BEQ t_br
    CMP #2
    BEQ t_bd
    ; left
    LDA bx
    SEC
    SBC #3
    STA bx
    CMP #12
    BCS t_en
    JMP t_bkill
t_bu:
    LDA by
    SEC
    SBC #3
    STA by
    CMP #32
    BCS t_en
    JMP t_bkill
t_br:
    LDA bx
    CLC
    ADC #3
    STA bx
    CMP #240
    BCC t_en
    JMP t_bkill
t_bd:
    LDA by
    CLC
    ADC #3
    STA by
    CMP #216
    BCC t_en
t_bkill:
    LDA #0
    STA bact

t_en:
    ; Enemy 1 descends & patrols toward base
    LDA frame
    AND #1
    BNE t_col
    INC e1y
    LDA e1y
    CMP #204
    BCC t_e2m
    LDA #40
    STA e1y
    JSR random
    AND #$7F
    CLC
    ADC #32
    STA e1x
t_e2m:
    INC e2y
    LDA e2y
    CMP #204
    BCC t_col
    LDA #40
    STA e2y
    JSR random
    AND #$7F
    CLC
    ADC #96
    STA e2x

t_col:
    LDA bact
    BNE t_col1
    JMP t_done
t_col1:
    ; Check bullet vs e1
    LDA bx
    SEC
    SBC e1x
    BCS t_c1x
    EOR #$FF
    CLC
    ADC #1
t_c1x:
    CMP #10
    BCS t_col2
    LDA by
    SEC
    SBC e1y
    BCS t_c1y
    EOR #$FF
    CLC
    ADC #1
t_c1y:
    CMP #10
    BCS t_col2
    LDA #0
    STA bact
    LDA #36
    STA e1y
    JSR random
    AND #$7F
    CLC
    ADC #24
    STA e1x
    JSR add_score
    JSR sfx_boom
    JMP t_done
t_col2:
    LDA bx
    SEC
    SBC e2x
    BCS t_c2x
    EOR #$FF
    CLC
    ADC #1
t_c2x:
    CMP #10
    BCS t_done
    LDA by
    SEC
    SBC e2y
    BCS t_c2y
    EOR #$FF
    CLC
    ADC #1
t_c2y:
    CMP #10
    BCS t_done
    LDA #0
    STA bact
    LDA #36
    STA e2y
    JSR random
    AND #$7F
    CLC
    ADC #96
    STA e2x
    JSR add_score
    JSR sfx_boom
t_done:
    RTS

draw_sprites:
    ; 0: Player Tank (tile $20 + pdir)
    LDA py
    STA $0200
    LDA #$20
    CLC
    ADC pdir
    STA $0201
    LDA #0
    STA $0202
    LDA px
    STA $0203

    ; 1: Bullet
    LDA bact
    BEQ t_hb
    LDA by
    STA $0204
    LDA #$24
    STA $0205
    LDA #1
    STA $0206
    LDA bx
    STA $0207
    JMP t_de
t_hb:
    LDA #$FF
    STA $0204
t_de:
    ; 2: Enemy 1, 3: Enemy 2
    LDA e1y
    STA $0208
    LDA #$22        ; tank down
    STA $0209
    LDA #2
    STA $020A
    LDA e1x
    STA $020B

    LDA e2y
    STA $020C
    LDA #$22
    STA $020D
    LDA #2
    STA $020E
    LDA e2x
    STA $020F
    RTS

palettes:
    .db $0F,$10,$16,$28, $0F,$16,$27,$38, $0F,$10,$16,$28, $0F,$10,$16,$28
    .db $0F,$28,$17,$30, $0F,$30,$28,$16, $0F,$12,$21,$30, $0F,$1A,$2A,$30

    .pad $FFFA
    .dw nmi, reset, irq
'''

# ---- 5. BALON.NES ("Panah Balon" — Pooyan-inspired vertical bow defense) -----

BALON_ASM = COMMON_HEADER + r'''
draw_bg:
    LDA #$20
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDA #0
    STA row
ba_r:
    LDA #0
    STA col
ba_c:
    LDA row
    CMP #26
    BCS ba_grass
    LDA col
    CMP #28
    BCS ba_cliff
    LDA #0
    JMP ba_put
ba_cliff:
    LDA #2
    JMP ba_put
ba_grass:
    LDA #1
ba_put:
    STA PPUDATA
    INC col
    LDA col
    CMP #32
    BNE ba_c
    INC row
    LDA row
    CMP #30
    BNE ba_r
    LDX #64
    LDA #0
ba_at:
    STA PPUDATA
    DEX
    BNE ba_at
    RTS

init_game:
    LDA #212
    STA px
    LDA #120
    STA py
    LDA #44
    STA e1x
    LDA #40
    STA e1y
    LDA #104
    STA e2x
    LDA #90
    STA e2y
    LDA #156
    STA e3x
    LDA #60
    STA e3y
    RTS

tick_game:
    ; Elevator Up / Down
    LDA buttons
    AND #8
    BEQ ba_noU
    LDA py
    CMP #36
    BCC ba_noU
    DEC py
    DEC py
ba_noU:
    LDA buttons
    AND #4
    BEQ ba_noD
    LDA py
    CMP #196
    BCS ba_noD
    INC py
    INC py
ba_noD:
    ; Fire arrow Left (A or B)
    LDA buttons
    AND #$C0
    BEQ ba_arr
    LDA bact
    BNE ba_arr
    LDA #1
    STA bact
    LDA px
    SEC
    SBC #6
    STA bx
    LDA py
    STA by
    JSR sfx_high

ba_arr:
    LDA bact
    BEQ ba_bal
    LDA bx
    SEC
    SBC #4
    STA bx
    CMP #8
    BCS ba_bal
    LDA #0
    STA bact

ba_bal:
    ; Descend 3 balloon wolves slowly
    LDA frame
    AND #1
    BNE ba_hit
    INC e1y
    LDA e1y
    CMP #204
    BCC ba_b2
    LDA #32
    STA e1y
ba_b2:
    INC e2y
    LDA e2y
    CMP #204
    BCC ba_b3
    LDA #32
    STA e2y
ba_b3:
    INC e3y
    LDA e3y
    CMP #204
    BCC ba_hit
    LDA #32
    STA e3y

ba_hit:
    LDA bact
    BNE ba_hit1
    JMP ba_done
ba_hit1:
    ; Arrow vs e1
    LDA bx
    SEC
    SBC e1x
    BCS ba_h1x
    EOR #$FF
    CLC
    ADC #1
ba_h1x:
    CMP #10
    BCS ba_hit2
    LDA by
    SEC
    SBC e1y
    BCS ba_h1y
    EOR #$FF
    CLC
    ADC #1
ba_h1y:
    CMP #10
    BCS ba_hit2
    LDA #0
    STA bact
    LDA #32
    STA e1y
    JSR random
    AND #$3F
    CLC
    ADC #24
    STA e1x
    JSR add_score
    JSR sfx_boom
    JMP ba_done
ba_hit2:
    LDA bx
    SEC
    SBC e2x
    BCS ba_h2x
    EOR #$FF
    CLC
    ADC #1
ba_h2x:
    CMP #10
    BCS ba_hit3
    LDA by
    SEC
    SBC e2y
    BCS ba_h2y
    EOR #$FF
    CLC
    ADC #1
ba_h2y:
    CMP #10
    BCS ba_hit3
    LDA #0
    STA bact
    LDA #32
    STA e2y
    JSR random
    AND #$3F
    CLC
    ADC #72
    STA e2x
    JSR add_score
    JSR sfx_boom
    JMP ba_done
ba_hit3:
    LDA bx
    SEC
    SBC e3x
    BCS ba_h3x
    EOR #$FF
    CLC
    ADC #1
ba_h3x:
    CMP #10
    BCS ba_done
    LDA by
    SEC
    SBC e3y
    BCS ba_h3y
    EOR #$FF
    CLC
    ADC #1
ba_h3y:
    CMP #10
    BCS ba_done
    LDA #0
    STA bact
    LDA #32
    STA e3y
    JSR random
    AND #$3F
    CLC
    ADC #116
    STA e3x
    JSR add_score
    JSR sfx_boom
ba_done:
    RTS

draw_sprites:
    LDA py
    STA $0200
    LDA #$20
    STA $0201
    LDA #0
    STA $0202
    LDA px
    STA $0203

    LDA bact
    BEQ ba_ha
    LDA by
    STA $0204
    LDA #$21
    STA $0205
    LDA #1
    STA $0206
    LDA bx
    STA $0207
    JMP ba_db
ba_ha:
    LDA #$FF
    STA $0204
ba_db:
    LDA e1y
    STA $0208
    LDA #$22
    STA $0209
    LDA #2
    STA $020A
    LDA e1x
    STA $020B

    LDA e2y
    STA $020C
    LDA #$22
    STA $020D
    LDA #1
    STA $020E
    LDA e2x
    STA $020F

    LDA e3y
    STA $0210
    LDA #$22
    STA $0211
    LDA #3
    STA $0212
    LDA e3x
    STA $0213
    RTS

palettes:
    .db $22,$1A,$17,$30, $22,$1A,$17,$30, $22,$1A,$17,$30, $22,$1A,$17,$30
    .db $22,$25,$17,$30, $22,$28,$38,$30, $22,$16,$0F,$30, $22,$13,$24,$30

    .pad $FFFA
    .dw nmi, reset, irq
'''

# ---- 6. BOMBA.NES ("Raja Bomba" — Bomberman-inspired grid arena) -------------

BOMBA_ASM = COMMON_HEADER + r'''
draw_bg:
    LDA #$20
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDA #0
    STA row
bo_r:
    LDA #0
    STA col
bo_c:
    LDA row
    CMP #3
    BCC bo_grass
    CMP #4
    BEQ bo_stone
    CMP #27
    BCS bo_stone
    LDA col
    CMP #1
    BCC bo_stone
    CMP #31
    BCS bo_stone
    ; Classic Bomberman interior stone pillars every 4x4
    LDA row
    AND #3
    CMP #2
    BNE bo_grass
    LDA col
    AND #3
    CMP #2
    BEQ bo_stone
bo_grass:
    LDA #1
    JMP bo_put
bo_stone:
    LDA #2
bo_put:
    STA PPUDATA
    INC col
    LDA col
    CMP #32
    BNE bo_c
    INC row
    LDA row
    CMP #30
    BNE bo_r
    LDX #64
    LDA #0
bo_at:
    STA PPUDATA
    DEX
    BNE bo_at
    RTS

init_game:
    LDA #32
    STA px
    LDA #56
    STA py
    LDA #192
    STA e1x
    LDA #88
    STA e1y
    LDA #1
    STA e1d
    LDA #128
    STA e2x
    LDA #168
    STA e2y
    LDA #$FF
    STA e2d
    RTS

tick_game:
    ; D-pad movement in Bomberman grid
    LDA buttons
    AND #1
    BEQ bo_noR
    LDA px
    CMP #232
    BCS bo_noR
    INC px
bo_noR:
    LDA buttons
    AND #2
    BEQ bo_noL
    LDA px
    CMP #14
    BCC bo_noL
    DEC px
bo_noL:
    LDA buttons
    AND #4
    BEQ bo_noD
    LDA py
    CMP #204
    BCS bo_noD
    INC py
bo_noD:
    LDA buttons
    AND #8
    BEQ bo_noU
    LDA py
    CMP #44
    BCC bo_noU
    DEC py
bo_noU:
    ; Plant bomb on A or B
    LDA buttons
    AND #$C0
    BEQ bo_bomb
    LDA bact
    BNE bo_bomb
    LDA #1
    STA bact
    LDA px
    STA bx
    LDA py
    STA by
    LDA #55
    STA timer
    JSR sfx_mid

bo_bomb:
    LDA bact
    BEQ bo_en
    CMP #1
    BNE bo_blast
    DEC timer
    BNE bo_en
    ; Detonate!
    LDA #2
    STA bact
    LDA #18
    STA timer
    JSR sfx_boom
    ; Check cross blast vs e1 (within 24px on same row or col)
    LDA bx
    SEC
    SBC e1x
    BCS bo_c1x
    EOR #$FF
    CLC
    ADC #1
bo_c1x:
    CMP #26
    BCS bo_ck2
    LDA by
    SEC
    SBC e1y
    BCS bo_c1y
    EOR #$FF
    CLC
    ADC #1
bo_c1y:
    CMP #26
    BCS bo_ck2
    JSR add_score
    JSR random
    AND #$7F
    CLC
    ADC #64
    STA e1x
bo_ck2:
    LDA bx
    SEC
    SBC e2x
    BCS bo_c2x
    EOR #$FF
    CLC
    ADC #1
bo_c2x:
    CMP #26
    BCS bo_en
    LDA by
    SEC
    SBC e2y
    BCS bo_c2y
    EOR #$FF
    CLC
    ADC #1
bo_c2y:
    CMP #26
    BCS bo_en
    JSR add_score
    JSR random
    AND #$7F
    CLC
    ADC #48
    STA e2x
    JMP bo_en
bo_blast:
    DEC timer
    BNE bo_en
    LDA #0
    STA bact

bo_en:
    LDA frame
    AND #1
    BNE bo_done
    LDA e1x
    CLC
    ADC e1d
    STA e1x
    CMP #28
    BCC bo_f1
    CMP #224
    BCC bo_m2
bo_f1:
    LDA e1d
    EOR #$FF
    CLC
    ADC #1
    STA e1d
bo_m2:
    LDA e2x
    CLC
    ADC e2d
    STA e2x
    CMP #28
    BCC bo_f2
    CMP #224
    BCC bo_done
bo_f2:
    LDA e2d
    EOR #$FF
    CLC
    ADC #1
    STA e2d
bo_done:
    RTS

draw_sprites:
    ; 0: Bomberman hero
    LDA py
    STA $0200
    LDA #$20
    STA $0201
    LDA #0
    STA $0202
    LDA px
    STA $0203
    ; 1: Bomb / Blast center + 2,3 cross flames
    LDA bact
    BEQ bo_hb
    CMP #1
    BEQ bo_sbomb
    ; Explosion cross!
    LDA by
    STA $0204
    LDA #$22
    STA $0205
    LDA #1
    STA $0206
    LDA bx
    STA $0207
    LDA by
    STA $0208
    LDA #$22
    STA $0209
    LDA #1
    STA $020A
    LDA bx
    CLC
    ADC #12
    STA $020B
    LDA by
    STA $020C
    LDA #$22
    STA $020D
    LDA #1
    STA $020E
    LDA bx
    SEC
    SBC #12
    STA $020F
    JMP bo_de
bo_sbomb:
    LDA by
    STA $0204
    LDA #$21
    STA $0205
    LDA #1
    STA $0206
    LDA bx
    STA $0207
    LDA #$FF
    STA $0208
    STA $020C
    JMP bo_de
bo_hb:
    LDA #$FF
    STA $0204
    STA $0208
    STA $020C
bo_de:
    ; Enemies
    LDA e1y
    STA $0210
    LDA #$23
    STA $0211
    LDA #2
    STA $0212
    LDA e1x
    STA $0213
    LDA e2y
    STA $0214
    LDA #$23
    STA $0215
    LDA #3
    STA $0216
    LDA e2x
    STA $0217
    RTS

palettes:
    .db $1A,$1A,$10,$30, $1A,$1A,$10,$30, $1A,$1A,$10,$30, $1A,$1A,$10,$30
    .db $1A,$12,$16,$30, $1A,$0F,$16,$28, $1A,$26,$16,$30, $1A,$22,$12,$30

    .pad $FFFA
    .dw nmi, reset, irq
'''

# ---- 7. MAKAN.NES ("Makan Titik" — Pac-Man-inspired neon maze) ---------------

MAKAN_ASM = COMMON_HEADER + r'''
draw_bg:
    LDA #$20
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDA #0
    STA row
ma_r:
    LDA #0
    STA col
ma_c:
    LDA row
    CMP #3
    BCC ma_empty
    CMP #4
    BEQ ma_wall
    CMP #27
    BCS ma_wall
    LDA col
    CMP #1
    BCC ma_wall
    CMP #31
    BCS ma_wall
    ; Symmetrical maze blocks
    LDA row
    CMP #8
    BEQ ma_bar
    CMP #14
    BEQ ma_bar
    CMP #20
    BEQ ma_bar
    JMP ma_dot
ma_bar:
    LDA col
    CMP #5
    BCC ma_dot
    CMP #13
    BCC ma_wall
    CMP #19
    BCC ma_dot
    CMP #27
    BCC ma_wall
ma_dot:
    LDA row
    AND #1
    BNE ma_empty
    LDA col
    AND #1
    BNE ma_empty
    LDA #2          ; pellet
    JMP ma_put
ma_wall:
    LDA #1
    JMP ma_put
ma_empty:
    LDA #0
ma_put:
    STA PPUDATA
    INC col
    LDA col
    CMP #32
    BNE ma_c
    INC row
    LDA row
    CMP #30
    BNE ma_r
    LDX #64
    LDA #0
ma_at:
    STA PPUDATA
    DEX
    BNE ma_at
    RTS

init_game:
    LDA #124
    STA px
    LDA #184
    STA py
    LDA #64
    STA e1x
    LDA #88
    STA e1y
    LDA #1
    STA e1d
    LDA #184
    STA e2x
    LDA #136
    STA e2y
    LDA #$FF
    STA e2d
    LDA #124
    STA cx
    LDA #88
    STA cy
    RTS

tick_game:
    LDA buttons
    AND #1
    BEQ ma_noR
    LDA px
    CMP #232
    BCS ma_noR
    INC px
ma_noR:
    LDA buttons
    AND #2
    BEQ ma_noL
    LDA px
    CMP #14
    BCC ma_noL
    DEC px
ma_noL:
    LDA buttons
    AND #4
    BEQ ma_noD
    LDA py
    CMP #204
    BCS ma_noD
    INC py
ma_noD:
    LDA buttons
    AND #8
    BEQ ma_noU
    LDA py
    CMP #44
    BCC ma_noU
    DEC py
ma_noU:
    ; Eat golden power orb
    LDA px
    SEC
    SBC cx
    BCS ma_cxp
    EOR #$FF
    CLC
    ADC #1
ma_cxp:
    CMP #10
    BCS ma_ghosts
    LDA py
    SEC
    SBC cy
    BCS ma_cyp
    EOR #$FF
    CLC
    ADC #1
ma_cyp:
    CMP #10
    BCS ma_ghosts
    JSR add_score
    JSR sfx_high
    JSR random
    AND #$BF
    CLC
    ADC #24
    STA cx
    JSR random
    AND #$7F
    CLC
    ADC #56
    STA cy

ma_ghosts:
    LDA e1x
    CLC
    ADC e1d
    STA e1x
    CMP #20
    BCC ma_f1
    CMP #228
    BCC ma_g2
ma_f1:
    LDA e1d
    EOR #$FF
    CLC
    ADC #1
    STA e1d
ma_g2:
    LDA e2x
    CLC
    ADC e2d
    STA e2x
    CMP #20
    BCC ma_f2
    CMP #228
    BCC ma_col
ma_f2:
    LDA e2d
    EOR #$FF
    CLC
    ADC #1
    STA e2d

ma_col:
    ; Ghost touch resets hero
    LDA px
    SEC
    SBC e1x
    BCS ma_g1x
    EOR #$FF
    CLC
    ADC #1
ma_g1x:
    CMP #8
    BCS ma_done
    LDA py
    SEC
    SBC e1y
    BCS ma_g1y
    EOR #$FF
    CLC
    ADC #1
ma_g1y:
    CMP #8
    BCS ma_done
    JSR sfx_mid
    LDA #124
    STA px
    LDA #184
    STA py
ma_done:
    RTS

draw_sprites:
    LDA py
    STA $0200
    LDA #$20
    STA $0201
    LDA #0
    STA $0202
    LDA px
    STA $0203

    LDA cy
    STA $0204
    LDA #$22
    STA $0205
    LDA #0
    STA $0206
    LDA cx
    STA $0207

    LDA e1y
    STA $0208
    LDA #$21
    STA $0209
    LDA #1
    STA $020A
    LDA e1x
    STA $020B

    LDA e2y
    STA $020C
    LDA #$21
    STA $020D
    LDA #2
    STA $020E
    LDA e2x
    STA $020F
    RTS

palettes:
    .db $0F,$12,$21,$28, $0F,$12,$21,$28, $0F,$12,$21,$28, $0F,$12,$21,$28
    .db $0F,$28,$38,$28, $0F,$16,$0F,$30, $0F,$2C,$0F,$30, $0F,$25,$0F,$30

    .pad $FFFA
    .dw nmi, reset, irq
'''

# ---- 8. NAGA.NES ("Naga Jalanan" — Double Dragon-inspired street brawler) ----

NAGA_ASM = COMMON_HEADER + r'''
draw_bg:
    LDA #$20
    STA PPUADDR
    LDA #$00
    STA PPUADDR
    LDA #0
    STA row
na_r:
    LDA #0
    STA col
na_c:
    LDA row
    CMP #4
    BCC na_sky
    CMP #14
    BCC na_wall
    CMP #15
    BEQ na_curb
    LDA #0          ; asphalt street lane
    JMP na_put
na_curb:
    LDA #1
    JMP na_put
na_wall:
    LDA #2
    JMP na_put
na_sky:
    LDA #0
na_put:
    STA PPUDATA
    INC col
    LDA col
    CMP #32
    BNE na_c
    INC row
    LDA row
    CMP #30
    BNE na_r
    LDX #64
    LDA #0
na_at:
    STA PPUDATA
    DEX
    BNE na_at
    RTS

init_game:
    LDA #96
    STA px
    LDA #168
    STA py
    LDA #210
    STA e1x
    LDA #168
    STA e1y
    LDA #228
    STA e2x
    LDA #192
    STA e2y
    RTS

tick_game:
    ; 2.5D belt-scroller walk (X + street lane Y 136..210)
    LDA buttons
    AND #1
    BEQ na_noR
    LDA px
    CMP #232
    BCS na_noR
    INC px
    INC px
na_noR:
    LDA buttons
    AND #2
    BEQ na_noL
    LDA px
    CMP #12
    BCC na_noL
    DEC px
    DEC px
na_noL:
    LDA buttons
    AND #4
    BEQ na_noD
    LDA py
    CMP #208
    BCS na_noD
    INC py
na_noD:
    LDA buttons
    AND #8
    BEQ na_noU
    LDA py
    CMP #132
    BCC na_noU
    DEC py
na_noU:
    ; Punch (A) or Kick (B) strike box
    LDA timer
    BEQ na_chkAtk
    DEC timer
    JMP na_thugs
na_chkAtk:
    LDA buttons
    AND #$C0
    BEQ na_thugs
    LDA #12
    STA timer
    JSR sfx_high
    ; Check strike vs Thug 1 (range 22px X, 14px Y)
    LDA px
    SEC
    SBC e1x
    BCS na_a1x
    EOR #$FF
    CLC
    ADC #1
na_a1x:
    CMP #24
    BCS na_atk2
    LDA py
    SEC
    SBC e1y
    BCS na_a1y
    EOR #$FF
    CLC
    ADC #1
na_a1y:
    CMP #14
    BCS na_atk2
    JSR add_score
    JSR sfx_boom
    LDA #236
    STA e1x
    JSR random
    AND #$3F
    CLC
    ADC #140
    STA e1y
na_atk2:
    LDA px
    SEC
    SBC e2x
    BCS na_a2x
    EOR #$FF
    CLC
    ADC #1
na_a2x:
    CMP #24
    BCS na_thugs
    LDA py
    SEC
    SBC e2y
    BCS na_a2y
    EOR #$FF
    CLC
    ADC #1
na_a2y:
    CMP #14
    BCS na_thugs
    JSR add_score
    JSR sfx_boom
    LDA #240
    STA e2x
    JSR random
    AND #$3F
    CLC
    ADC #140
    STA e2y

na_thugs:
    ; Thugs stalk toward player on every 3rd frame
    LDA frame
    AND #3
    BNE na_done
    LDA e1x
    CMP px
    BCC na_e1r
    DEC e1x
    JMP na_e1y
na_e1r:
    INC e1x
na_e1y:
    LDA e1y
    CMP py
    BCC na_e1d
    DEC e1y
    JMP na_e2
na_e1d:
    INC e1y
na_e2:
    LDA e2x
    CMP px
    BCC na_e2r
    DEC e2x
    JMP na_e2y
na_e2r:
    INC e2x
na_e2y:
    LDA e2y
    CMP py
    BCC na_e2d
    DEC e2y
    JMP na_done
na_e2d:
    INC e2y
na_done:
    RTS

draw_sprites:
    LDA py
    STA $0200
    LDA #$20
    STA $0201
    LDA #0
    STA $0202
    LDA px
    STA $0203

    ; Strike fist/kick flash when timer > 0
    LDA timer
    BEQ na_hf
    LDA py
    STA $0204
    LDA #$22
    STA $0205
    LDA #2
    STA $0206
    LDA px
    CLC
    ADC #9
    STA $0207
    JMP na_dt
na_hf:
    LDA #$FF
    STA $0204
na_dt:
    LDA e1y
    STA $0208
    LDA #$21
    STA $0209
    LDA #1
    STA $020A
    LDA e1x
    STA $020B

    LDA e2y
    STA $020C
    LDA #$21
    STA $020D
    LDA #3
    STA $020E
    LDA e2x
    STA $020F
    RTS

palettes:
    .db $0F,$10,$06,$30, $0F,$10,$06,$30, $0F,$10,$06,$30, $0F,$10,$06,$30
    .db $0F,$12,$27,$30, $0F,$16,$27,$30, $0F,$28,$38,$30, $0F,$1A,$27,$30

    .pad $FFFA
    .dw nmi, reset, irq
'''


def build_all():
    digits = {0x10 + d: rows for d, rows in DIGITS.items()}
    specs = [
        ('KEBUN.NES', KEBUN_ASM, {**digits, 1: GRASS, 2: FLOWER_BG, 0x20: BEE_SP, 0x21: BLOOM_SP}),
        ('LOMPAT.NES', LOMPAT_ASM, {**digits, 1: GROUND, 2: BRICK, 3: QBLOCK, 4: CLOUD, 0x20: HERO_JUMP, 0x21: COIN, 0x22: GOOMBA}),
        ('KOMANDO.NES', KOMANDO_ASM, {**digits, 1: STONE, 2: BRICK, 0x20: SOLDIER, 0x21: BULLET, 0x22: THUG}),
        ('TANK90.NES', TANK90_ASM, {**digits, 1: STONE, 2: BRICK, 3: EAGLE, 0x20: TANK_U, 0x21: TANK_R, 0x22: TANK_D, 0x23: TANK_L, 0x24: BULLET}),
        ('BALON.NES', BALON_ASM, {**digits, 1: GRASS, 2: STONE, 0x20: BASKET, 0x21: ARROW, 0x22: BALLOON}),
        ('BOMBA.NES', BOMBA_ASM, {**digits, 1: GRASS, 2: STONE, 0x20: BOMBER, 0x21: BOMB, 0x22: BLAST, 0x23: GOOMBA}),
        ('MAKAN.NES', MAKAN_ASM, {**digits, 1: WALL_BLUE, 2: PELLET, 0x20: PACMAN, 0x21: GHOST, 0x22: COIN}),
        ('NAGA.NES', NAGA_ASM, {**digits, 1: STONE, 2: BRICK, 0x20: FIGHTER, 0x21: THUG, 0x22: BLAST}),
    ]
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    out_dir = os.path.join(root, 'assets', 'nes')
    os.makedirs(out_dir, exist_ok=True)
    for fname, src, tiles in specs:
        rom, labels = pack_ines(src, make_chr(tiles))
        out = os.path.join(out_dir, fname)
        with open(out, 'wb') as f:
            f.write(rom)
        print(f'{fname:12s} {len(rom):5d} bytes  reset=${labels["reset"]:04X}  nmi=${labels["nmi"]:04X}')


if __name__ == '__main__':
    build_all()
