"""Build the two embedded Simplified Chinese faces from Resource Han Rounded CN 0.990."""
from hashlib import sha256
from pathlib import Path
from shutil import copyfile
from fontTools import subset
from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT/'.work'/'look'
DEST = ROOT/'data'/'fonts'
FAMILY = 'Petit Kitchen Round SC'
DIGESTS = {
    'ResourceHanRoundedCN-Medium.ttf':'b2ec1727fbc04b70255db6cb71be0eca3b7a7167ef11655059c5576cc920143f',
    'ResourceHanRoundedCN-Bold.ttf':'f713907a21a10701cd68a7ce3e345ccdce46c789e1809d65ace54e095d7107c3',
    'RHR-OFL.txt':'7abe5f490780cd2fd5a67502b993e244ef87d631fb7b98244e9819ff590da4af',
}

def collect():
    text = ''.join(p.read_text(encoding='utf8') for p in (ROOT/'src').glob('*.cs'))
    for source in (ROOT/'android/app/src/main/java').rglob('*.kt'):
        text += ''.join(ch for ch in source.read_text(encoding='utf8') if '\u3400' <= ch <= '\u9fff')
    # The offline credits view also uses the embedded typeface.
    text += (ROOT/'docs'/'NOTICE.txt').read_text(encoding='utf8')
    text += (ROOT/'LICENSE').read_text(encoding='utf8')
    text += (CACHE/'RHR-OFL.txt').read_text(encoding='utf8')
    for filename in ('recipes','ingredients','groups'):
        text += (ROOT/'data'/(filename+'.json')).read_text(encoding='utf8')
    return set(text + '☆★✓♡♥·≤≥↑↓＋−×…「」！？，。、：（）—～') | set(map(chr,range(32,127)))

def verify_radicals(font):
    """A single contour across the grass radical distinguishes these CN glyphs."""
    cmap=font.getBestCmap()
    em=font['head'].unitsPerEm
    for char in '菜草莓蔬蘑菇茶':
        glyph=font['glyf'][cmap[ord(char)]]
        points,ends,_=glyph.getCoordinates(font['glyf'])
        start=0
        for end in ends:
            xs,ys=zip(*points[start:end+1])
            if min(ys)>em*.54 and min(xs)<em*.15 and max(xs)>em*.85:
                break
            start=end+1
        else:
            raise ValueError('Disconnected grass radical in '+char)

def face(source, weight, style, chars):
    font=TTFont(CACHE/source,recalcTimestamp=False)
    options=subset.Options()
    options.layout_features=[]
    options.hinting=False
    options.name_IDs=['*']
    options.drop_tables+=['BASE','GPOS','GSUB','GDEF','vhea','vmtx']
    cut=subset.Subsetter(options=options)
    cut.populate(text=''.join(sorted(chars)))
    cut.subset(font)
    verify_radicals(font)
    missing=[x for x in chars if not x.isspace() and ord(x) not in font.getBestCmap()]
    if missing:
        raise ValueError('Missing glyphs: '+''.join(missing))

    nt=font['name']
    nt.names=[r for r in nt.names if r.nameID in (0,5,8,9,11,12,13,14)]
    for idx,value in {1:FAMILY,2:style,3:FAMILY+' '+style+' 1',4:FAMILY+' '+style,
                      6:'PetitKitchenRoundSC-'+style,16:FAMILY,17:style}.items():
        nt.setName(value,idx,3,1,1033)
    os2=font['OS/2']
    os2.usWeightClass=weight
    os2.version=max(os2.version,4)
    os2.fsSelection=(os2.fsSelection & ~0x60) | 0x80 | (32 if weight==700 else 64)
    font['head'].macStyle=1 if weight==700 else 0
    # Use the same baseline for both faces, keeping the original Win clipping bounds.
    font['hhea'].ascent=os2.sTypoAscender=970
    font['hhea'].descent=os2.sTypoDescender=-210
    font['hhea'].lineGap=os2.sTypoLineGap=0
    filename=DEST/(style.lower()+'.ttf')
    font.save(filename)
    print(style,len(font.getBestCmap()),'glyphs, connected radicals verified,',filename.stat().st_size,'bytes')

if __name__=='__main__':
    DEST.mkdir(exist_ok=True)
    for name,digest in DIGESTS.items():
        if sha256((CACHE/name).read_bytes()).hexdigest()!=digest:
            raise ValueError('Unexpected source file: '+name)
    chars=collect()
    face('ResourceHanRoundedCN-Medium.ttf',400,'Regular',chars)
    face('ResourceHanRoundedCN-Bold.ttf',700,'Bold',chars)
    copyfile(CACHE/'RHR-OFL.txt',DEST/'OFL.txt')
