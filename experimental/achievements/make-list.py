import json
CAM='I:0xX508fc4_'; PL=CAM+'I:0xX000218_'
CHR='h5f524843'                      # "CHR_": the camera follows a character, so a level is being played
NAME=PL+'0xX000008='+CHR; WAS=PL+'d0xX000008='+CHR
c=lambda off,op,pre='':PL+'I:0xX0001fc_I:0xX000000_%sfF%06x%s'%(pre,off,op)
v=lambda off,op,pre='':PL+'I:0xX0001fc_I:0xX00000c_%sfF%06x%s'%(pre,off,op)
ALIEN,COMBO=0x3c,0x20; HP,DEAD=0x78,0x80
def fight(slot,ident):  # the manager's name, MGR_Arena01_Area<ident>; its id is random in every session
    b='I:0xX%06x_'%slot
    return '_'.join([b+'0xX00000c=h6e657241', b+'0xX000010=h5f313061', b+'0xX000018=h%08x'%int.from_bytes((ident+chr(0)).encode(),'little'), b+'I:0xX0001fc_I:0xX000000_dfF00006c=f0.0', b+'I:0xX0001fc_I:0xX000000_fF00006c=f1.0'])
F1=fight(0x50b28c,'01a'); F2=fight(0x50ac10,'01b')
A=[
 dict(id=1,title='Pier Review',description='Win your first fight at the pier',points=5,type='progression',trigger=F1),
 dict(id=2,title='Try This On for Size',description='Use the Omnitrix to turn into an alien',points=5,trigger='_'.join([NAME,WAS,v(ALIEN,'=f0.0','d'),v(ALIEN,'>f0.0')])),
 dict(id=3,title='Not Quite Myself',description='Win the first fight at the pier while you are an alien',points=10,trigger='_'.join([F1,NAME,v(ALIEN,'>f0.0')])),
 dict(id=4,title='Quick Change',description='Turn into Swampfire and Big Chill without leaving the level or being defeated',points=10,
      trigger='_'.join([NAME,v(ALIEN,'=f1.0.1.'),v(ALIEN,'=f2.0.1.'),PL+'R:0xX000008!='+CHR])),
 dict(id=5,title='Lucky Seven',description='Land a 7-hit combo',points=10,trigger='_'.join([NAME,WAS,v(COMBO,'<f7.0','d'),v(COMBO,'>=f7.0')])),
 dict(id=6,title='Pocketful of Points',description='Collect your first 25 Omnitrix Points',points=5,
      trigger='_'.join(['0xX8a8d44=3','fF8a8d48=f0.0','dfF8a8d4c<f25.0','fF8a8d4c>=f25.0',NAME,WAS])),
 dict(id=7,title='Knight Shift',description='Clear all eight Forever Knights out of the second fight at the pier',points=10,type='progression',trigger=F2),
 dict(id=8,title='Close Call',description='Win one of the first two fights at the pier with 30 Stamina or less',points=25,
      trigger='S'.join(['_'.join([NAME,c(HP,'>f0.0'),c(HP,'<=f30.0')]),F1,F2])),
 dict(id=9,title='Second Wind',description='Be defeated in the second fight at the pier, then go back and win it',points=10,
      trigger='_'.join([PL+'I:0xX0001fc_I:0xX000000_fF000080=f1.0.1.',F2,'I:0xX50ac10_R:0xX000018!=h00623130'])),
]
json.dump(dict(format=1,game='ben-10-alien-force',source='memory',console='ps2',versions='>=0.1',achievements=A),open('ben10-draft.json','w'),indent=2)
