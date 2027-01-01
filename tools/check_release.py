"""Verify the local release without running the app, the installer or the portable scripts."""
from hashlib import sha256
from pathlib import Path
import re
import sys
from zipfile import ZipFile, BadZipFile

ROOT = Path(__file__).resolve().parents[1]


def require(ok, message):
    if not ok:
        raise ValueError(message)


def verify(root):
    dist = root / 'dist'
    program = (root / 'src/Program.cs').read_text(encoding='utf-8')
    match = re.search(r'AssemblyVersion\("(\d+\.\d+\.\d+)\.\d+"\)', program)
    require(match, 'Could not determine the project version')
    version = match.group(1)
    setup = f'WinDock-Setup-{version}.exe'
    alias = 'WinDock-Setup.exe'
    portable = f'WinDock-{version}-portable.zip'
    expected = {setup, alias, portable}
    sums = {}
    for line in (dist / 'SHA256SUMS.txt').read_text(encoding='ascii').splitlines():
        digest, _, name = line.partition('  ')
        require(name in expected and name not in sums, 'Unexpected or repeated checksum entry')
        sums[name] = digest
    require(set(sums) == expected, 'Incomplete checksum file')
    for name in sorted(expected):
        digest = sha256((dist / name).read_bytes()).hexdigest()
        require(sums[name] == digest, f'Checksum mismatch in {name}')
    installer = (dist / setup).read_bytes()
    app = (root / 'bin/WinDock.exe').read_bytes()
    require(len(app) > 1024 and app[:2] == b'MZ' and installer[:2] == b'MZ', 'Missing executable header')
    require(installer == (dist / alias).read_bytes(), 'Installer alias differs')
    # The compiler stores embedded managed resources verbatim, prefixed by their length.
    require(installer.count(len(app).to_bytes(4, 'little') + app) == 1, 'Embedded app differs from this build')
    files = {
        'bin/WinDock.exe': 'bin/WinDock.exe', 'Install.bat': 'scripts/Install.bat',
        'Uninstall.bat': 'scripts/Uninstall.bat', 'README.md': 'docs/PORTABLE.md',
        'LICENSE.txt': 'LICENSE', 'NOTICE.md': 'NOTICE.md'
    }
    with ZipFile(dist / portable) as archive:
        prefix = f'WinDock-{version}/'
        require(sorted(archive.namelist()) == sorted(prefix + f for f in files), 'Unexpected ZIP contents')
        for name, path in files.items():
            source = (root / path).read_bytes()
            info = archive.getinfo(prefix + name)
            require(info.file_size == len(source) and archive.read(info) == source, f'ZIP mismatch in {name}')
    print(f'WinDock {version}: all 3 hashes, installer copies, embedded app and all 6 portable files verified.')


if __name__ == '__main__':
    try:
        verify(ROOT)
    except (OSError, BadZipFile, ValueError) as error:
        sys.exit(f'Release verification failed: {error}')
