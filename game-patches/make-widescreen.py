# make-widescreen.py : writes ben10-widescreen-2d.pnach (small assembler for the two routines + the draw list for films)
import re,struct
R={n:i for i,n in enumerate('zero at v0 v1 a0 a1 a2 a3 t0 t1 t2 t3 t4 t5 t6 t7 s0 s1 s2 s3 s4 s5 s6 s7 t8 t9 k0 k1 gp sp fp ra'.split())}
I=dict(lw=0x23,sw=0x2b,lq=0x1e,sq=0x1f,ld=0x37,sd=0x3f,swc1=0x39,lwc1=0x31)
def asm(base,text):
    L=[];lab={}
    for l in text.strip().splitlines():
        l=l.split('#')[0].strip()
        if not l: continue
        if l.endswith(':'): lab[l[:-1]]=base+4*len(L)
        else: L.append(l)
    out=[]
    for i,l in enumerate(L):
        pc=base+4*i;op,_,a=l.partition(' ');a=[x.strip() for x in a.split(',')] if a else []
        n=lambda s:lab[s] if s in lab else int(s,0)
        if op=='nop': w=0
        elif op in I:
            m=re.match(r'(-?\w+)\((\w+)\)',a[1]);rt=int(a[0][1:]) if a[0][0]=='f' and a[0][1:].isdigit() else R[a[0]]
            w=I[op]<<26|R[m[2]]<<21|rt<<16|(int(m[1],0)&0xffff)
        elif op=='addiu': w=9<<26|R[a[1]]<<21|R[a[0]]<<16|(n(a[2])&0xffff)
        elif op=='ori': w=13<<26|R[a[1]]<<21|R[a[0]]<<16|n(a[2])
        elif op=='lui': w=15<<26|R[a[0]]<<16|n(a[1])
        elif op=='or': w=R[a[1]]<<21|R[a[2]]<<16|R[a[0]]<<11|0x25
        elif op=='move': w=R[a[1]]<<21|R[a[0]]<<11|0x2d
        elif op in('beq','bne'): w=(4 if op=='beq' else 5)<<26|R[a[0]]<<21|R[a[1]]<<16|(((n(a[2])-pc-4)>>2)&0xffff)
        elif op in('j','jal'): w=(2 if op=='j' else 3)<<26|(n(a[0])>>2&0x3ffffff)
        elif op=='andi': w=12<<26|R[a[1]]<<21|R[a[0]]<<16|n(a[2])
        elif op=='bltz': w=1<<26|R[a[0]]<<21|(((n(a[1])-pc-4)>>2)&0xffff)
        elif op=='jr': w=R[a[0]]<<21|8
        else: raise SystemExit('? '+l)
        out.append(w)
    return out
FILM=0x1D9890; LIST=0x1D99F0; END=0x1D9B30
film=asm(FILM,'''
addiu sp,sp,-16
sd ra,0(sp)
jal 0x1CD608          # queue the decoded picture (now sent to the depth buffer's memory)
nop
jal 0x1E36A0          # v0 = the buffer being drawn
nop
lw t3,4(v0)
lui v1,0x4e
lw a1,0x1a80(v1)      # end of the transfer list
lui t2,0x1000
ori t2,t2,20
sw t2,0(a1)
sw zero,4(a1)
sw zero,8(a1)
sw zero,12(a1)
addiu a1,a1,16
move a3,a1
lui t0,0x1e
addiu t0,t0,-0x6610   # LIST
addiu t1,zero,20
loop:
lq t2,0(t0)
addiu t0,t0,16
addiu t1,t1,-1
sq t2,0(a1)
bne t1,zero,loop
addiu a1,a1,16
sw a1,0x1a80(v1)
lui t2,8
or t3,t3,t2
sw t3,16(a3)          # FRAME_2 = that buffer, 512 wide
ld ra,0(sp)
jr ra
addiu sp,sp,16
''')
GRID=FILM+4*len(film)
grid=asm(GRID,'''
addiu sp,sp,-64
sd ra,0(sp)
sd s0,8(sp)
sd s1,16(sp)
sw a0,24(sp)
sw a1,28(sp)
sw a2,32(sp)
sw a3,36(sp)
sw t0,40(sp)
sw t1,44(sp)
lw t0,0x134(a0)       # top elements of the widget
beq t0,zero,out
nop
lw s0,0(t0)
beq s0,zero,out
move s1,s0
ring:
lw t1,12(s0)          # element name, letters 5 to 8
lui t2,0x6469
ori t2,t2,0x7247      # "Grid"
beq t1,t2,found
nop
lw s0,0x5c(s0)        # siblings form a ring
bne s0,s1,ring
nop
beq zero,zero,out
nop
found:
lw t0,0x9c(s0)
beq t0,zero,out
nop
lw s0,0(t0)
beq s0,zero,out
move s1,s0
spr:
lw t1,0xa4(s0)
lui t2,0x43e3
ori t2,t2,0x8000      # 455.0
bne t1,t2,skip
lui t2,0x4417
ori t2,t2,0xaaab      # 606.67
sw t2,0xa4(s0)
jal 0x24F378          # layout changed
move a0,s0
skip:
lw s0,0x5c(s0)
bne s0,s1,spr
nop
out:
lw a0,24(sp)
lw a1,28(sp)
lw a2,32(sp)
lw a3,36(sp)
lw t0,40(sp)
lw t1,44(sp)
ld ra,0(sp)
ld s0,8(sp)
ld s1,16(sp)
j 0x2468D8
addiu sp,sp,64
''')
CHK=0x1E2DD8
chk=asm(CHK,'''
lw t2,0x134(a0)       # a widget is about to be laid out: any elements?
beq t2,zero,no
lui t3,0x4f
addiu t3,t3,-0x34F8   # the list of open screens
lw t4,0xd4(t3)        # last entry
each:
bltz t4,no
lw t5,0x54(t3)
beq t5,zero,nxt
nop
lw t6,0x50(t5)
andi t6,t6,8          # has a full-screen picture behind it...
beq t6,zero,nxt
lw t6,0x134(t5)
beq t6,zero,nxt
nop
lw t6,0(t6)
beq t6,zero,nxt
lui t7,0x6469
lw t6,12(t6)
ori t7,t7,0x7247      # ...and a "Grid" of its own: the pause menu (not the title screen)
beq t6,t7,GRID
nop
nxt:
addiu t3,t3,4
beq zero,zero,each
addiu t4,t4,-1
no:
j 0x2468D8
nop
'''.replace('GRID',hex(GRID)))
assert len(chk)<=42
assert GRID+4*len(grid)<=LIST,(hex(GRID+4*len(grid)))
X=lambda x,y:(0x7000+x*16)|(0x7200+y*16)<<16
q=[(19|0x8000|1<<60,0xE),(0,0x4D),(0x1010000E0,0x4F),(0x30000,0x48),(0,0x3F),(0x206,0),(0x3F80000080000000,1),(X(0,0),5),(X(512,448),5),
 (0x1C00|8<<14|9<<26|9<<30|1<<35,7),(0x60,0x15),(5,9),(0x316,0),(11|8<<16,3),(X(64,0),5),((8192+11)|(7168+8)<<16,3),(X(448,448),5),(0x10000E0,0x4F),(0,0x48),(0,0x3F)]
lst=list(struct.unpack('<80I',b''.join(struct.pack('<QQ',*p) for p in q)))
o=[]
def put(a,ws,c): 
    o.append('// '+c); o.extend('patch=1,EE,%08X,word,%08X'%(a+4*i,w) for i,w in enumerate(ws)); 
put(0x11280C,[0x3C013FAA,0x3421AAAB,0x44811000,0x46020842],'Flat 2D camera (HUD, menus, text): the virtual screen is 853x480 instead of 640x480 (replaces an empty delay loop)')
put(0x112828,[0,0],'rest of that loop')
put(0x1D80F0,[0],'free 001D9890..001D9B2F: it built a copy list the game never uses')
put(0x1CDBF0,[3<<26|FILM>>2],'films: queue the picture through the routine below')
put(0x1CD690,[0x240300E0],'films: decoded picture goes to the depth buffer memory (not used by films)')
put(FILM,film,'films: then draw it at 3/4 width on a black screen')
put(0x2472A0,[3<<26|CHK>>2],'menus over the full-screen pause picture: widen the grid with the picture')
put(0x1E30C0,[0],'never send that unused copy list')
put(CHK,chk,'is the pause picture open? (replaces the code that sent the unused copy list)')
put(GRID,grid,'that routine')
put(LIST,lst,'draw list for films')
import os
here=os.path.dirname(os.path.abspath(__file__))
s='gametitle=Ben 10: Alien Force [NTSC-U] (SLUS_218.15) - HUD, menus and films for 16:9 (made by make-widescreen.py)\n\n'+'\n'.join(o)+'\n'
open(os.path.join(here,'ben10-widescreen-2d.pnach'),'w',newline='\n').write(s); print(hex(GRID),hex(GRID+4*len(grid)),len(o))
