"""Import original pack-card art, palettes/descriptions and source Shop membership."""
import json
import re
from import_original import PROJECT, DEST


def update_packs():
    source = (PROJECT/'Docs/Research/Phase02I/gml_GlobalScript_create_song_packs.gml').read_text(encoding='utf-8-sig')
    styles = {key: dict(color1=int(a), color2=int(b), description=json.loads(description))
              for key, a, b, description in re.findall(
                  r'(\w+):\s*\{\s*name:\s*"[^"]+",\s*songs:\s*\[[^\]]*\],\s*color1:\s*(\d+),\s*color2:\s*(\d+),\s*description:\s*("[^"]*")', source)}
    path = DEST/'packs.json';data = json.loads(path.read_text(encoding='utf-8'))
    packs = data['packs'];by_key = {p['key']: p for p in packs}
    for key, style in styles.items():
        if key in by_key: by_key[key].update(style)
    by_key['cha'].update(name='Chapter Alpha / NEUTRON:HEXIMA', description='Songs from Ch. Alpha + N:H')
    products = json.loads((DEST/'shop.json').read_text(encoding='utf-8'))['products']
    by_key['single']['songs'] = [p['songId'] for p in products if p['kind'] == 0]
    by_key['all'].update(color1=16777215, color2=16777215, description='Every song in the game.')
    by_key['all']['songs'] = list(dict.fromkeys(i for p in packs if p['key'] not in ('all', 'favourites', 'boundary-shatter') for i in p['songs']))
    by_key['favourites'].update(color1=16724480, color2=16711935, description='Songs marked as favorites.')
    shatter = by_key['boundary-shatter']
    shatter.update(color1=16777215, color2=8421504, description='Charts beyond the boundary.')
    packs.remove(shatter);packs.insert(packs.index(by_key['favourites'])+1, shatter)
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')


def main():
    update_packs()
    from import_gameplay_ui import main as import_ui
    import_ui(sprites=['sp_pack_object', 'sp_pack_gradient'], font_names=())
    print('Imported native pack cards, descriptions/palettes, 55 Shop songs and Favorites/Boundary Shatter order.')


if __name__ == '__main__': main()
