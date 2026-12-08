# Turn props json into the C# Props table lines for HubVillageBuilder.
import json, sys
props=json.load(open(sys.argv[1]))
COL={ # collider w,h in px at the foot (0 = none)
 'Hub_Portal':(80,14),'Hub_Observatory':(92,36),'Hub_ShopStall':(86,26),'Hub_Fountain':(66,30),'Hub_NoticeBoard':(34,8),
 'Hub_Cottage':(78,38),'Hub_House2':(66,34),'Hub_House3':(62,30),'Hub_MushroomHouse':(70,34),'Hub_StarTree':(16,8),
 'Hub_Sapling':(8,6),'Hub_Lamp':(6,4),'Hub_Bush':(30,10),'Hub_Crystals':(26,10),'Hub_GardenBed':(42,18),'Hub_Bench':(38,10),
 'Hub_Crates':(40,16),'Hub_Banner':(6,4),'Hub_Fence':(68,6),'Hub_Well':(42,22),'Hub_Signpost':(8,6),'Hub_Rocks':(32,12),
 'Hub_LanternString':(0,0),'Hub_Flowers':(0,0),'Hub_NPC_Sage':(18,8),'Hub_NPC_Merchant':(18,8),
 'Hub_House4':(96,40),'Hub_Laundry':(0,0),'Hub_Campfire':(56,18),'Hub_Bridge':(0,0),'Hub_StallFruit':(64,22),'Hub_StallCloth':(60,22),
 'Hub_Boat':(0,0),'Hub_Mailbox':(10,6),'Hub_Planter':(52,14),'Hub_RoundTree':(22,10),'Hub_Reeds':(0,0),'Hub_Cart':(46,16)}
SPOT={
 'Hub_Portal':'HubSpot.Kind.Portal, "출발 포털 (던전 지도)", "", new Vector2(0, -0.9f), 1.6f',
 'Hub_Observatory':'HubSpot.Kind.Unlock, "별 관측소 (해금)", "히든 진화 해금은 아직 준비 중이다.", new Vector2(0.2f, -0.8f), 1.7f',
 'Hub_ShopStall':'HubSpot.Kind.Shop, "떠돌이 상점", "영구 강화 상점은 아직 준비 중이다.", new Vector2(0, -0.8f), 1.6f',
 'Hub_NoticeBoard':'HubSpot.Kind.Board, "게시판", "아직 붙은 글이 없다.", new Vector2(0, -0.6f), 1.3f',
}
f=lambda v:('%gf'%v)
out=[]
for p in props:
    n=p['file']; cw,ch=COL[n]; x,y=p['x'],p['y']
    if n in SPOT:
        out.append(f'            S("{n}", {f(x)}, {f(y)}, {cw}, {ch}, {SPOT[n]}),')
        continue
    extra=''
    if p.get('decal'): out.append(f'            D("{n}", {f(x)}, {f(y)}),'); continue
    s=p.get('scale',1.0); fl=p.get('flip',False)
    if s!=1.0 or fl:
        out.append(f'            P("{n}", {f(x)}, {f(y)}, {cw}, {ch}, {f(s)}, {"true" if fl else "false"}),')
    else:
        out.append(f'            P("{n}", {f(x)}, {f(y)}, {cw}, {ch}),')
print('\n'.join(out))
