import sys,re,json,hashlib
csv, matchfx, out = sys.argv[1:4]
lines=open(csv,encoding='utf-8').read().splitlines()
blocks={};cur=None
for l in lines:
    if l.startswith('//'):continue
    if l.startswith('#START'):cur=l.split()[1];blocks[cur]=[];continue
    if l.startswith('#END'):cur=None;continue
    if cur:blocks[cur].append([x.strip() for x in l.split(';')])
src=open(matchfx,encoding='utf-8').read()
def arr(name):
    m=re.search(name+r'\s*=\s*new\s+\w+\[\]\[\]\s*\{(.*?)\};',src,re.S)
    return [[int(n) for n in re.findall(r'-?\d+',row)] for row in re.findall(r'\{([^{}]*)\}',m.group(1))]
labels=arr('worldMapCoordinates'); sea=arr('seaRoutesCoordinates')
assert len(labels)==42 and len(sea)==17
cards={int(r[0]):int(r[1]) for r in blocks['KARTE']}
countries=[]
for r in blocks['LAND']:
    i=int(r[0]); countries.append(dict(id=i,legacyName=r[1],continentId=int(r[2]),
        legacyNeighborIds=[int(x) for x in r[3:-1] if x],svgPath=r[-1],
        legacyUnitLabelPosition=dict(x=labels[i-1][0],y=labels[i-1][1]),cardUnitType={1:'infantry',2:'cavalry',3:'artillery'}[cards[i]]))
ids={c['id']:c for c in countries}
asym=[dict(from_=c['id'],to=n) for c in countries for n in c['legacyNeighborIds'] if c['id'] not in ids[n]['legacyNeighborIds']]
data=dict(
  _source=dict(repository='https://github.com/pbDS2h17a/VPR',commit=sys.argv[4],files=['src/resources/stammdaten4.csv','src/gui/MatchFX.java'],
     sha256=hashlib.sha256(open(csv,'rb').read()).hexdigest(),
     note='Unveraenderte Legacy-Werte. Nachbarschaften sind gerichtet wie in der Legacy-DB; Asymmetrien siehe legacyAsymmetricNeighbors.'),
  legacyRenderTransform=dict(canvas=[1920,1080],mapGroupScale=0.9,mapGroupRelocate=[1920/2-656,1080/2-432],unitLabelSize=[40,40],seaRouteOffset=20,
     note='JavaFX: Group mit Laenderpfaden wird auf 0.9 um ihren Mittelpunkt skaliert; Label-Koordinaten und Seewege sind absolute Canvas-Koordinaten.'),
  continents=[dict(id=int(r[0]),legacyName=r[1],bonus=int(r[2])) for r in blocks['KONTINENT']],
  countries=countries,
  legacySeaRoutes=[dict(x1=s[0],y1=s[1],x2=s[2],y2=s[3]) for s in sea],
  missions=[dict(id=int(r[0]),legacyText=';'.join(r[1:]).strip()) for r in blocks['MISSION']],
  playerColors=[dict(id=int(r[0]),legacyName=r[1],hex='#'+r[2]) for r in blocks['FARBE']],
  legacyAsymmetricNeighbors=[{'from':a['from_'],'to':a['to']} for a in asym])
json.dump(data,open(out,'w',encoding='utf-8'),ensure_ascii=False,indent=1)
print('ok',len(countries),asym)
