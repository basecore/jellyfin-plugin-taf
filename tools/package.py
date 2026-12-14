import hashlib
import json
import os
import re
from datetime import datetime, timezone
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

tag = os.environ['GITHUB_REF_NAME']
repo = os.environ['GITHUB_REPOSITORY']
if not re.fullmatch(r'v\d+\.\d+\.\d+\.\d+', tag):
    raise SystemExit('Use a four-part release tag, e.g. v0.1.0.0')
release = Path('release')
release.mkdir(exist_ok=True)
archive = release / f'Jellyfin.Plugin.Taf-{tag}.zip'
dll = Path('dist/Jellyfin.Plugin.Taf.dll')
with ZipFile(archive, 'w', compression=ZIP_DEFLATED) as bundle:
    bundle.write(dll, dll.name)
manifest = [{
    'guid': '3fb7aaf1-27f0-4772-a45d-b443abad4e95',
    'name': 'TAF Importer',
    'description': 'Imports local TAF audio and matching PNG covers.',
    'overview': 'Local TAF audiobook import',
    'owner': 'basecore',
    'category': 'General',
    'versions': [{
        'version': tag[1:],
        'targetAbi': '12.0.0.0',
        'sourceUrl': f'https://github.com/{repo}/releases/download/{tag}/{archive.name}',
        'checksum': hashlib.md5(archive.read_bytes(), usedforsecurity=False).hexdigest(),
        'timestamp': datetime.now(timezone.utc).isoformat(),
        'changelog': 'See the GitHub release notes.',
    }],
}]
(release / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
