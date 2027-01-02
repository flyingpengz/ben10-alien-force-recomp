"""Writes ../recomplauncher.json: how RecompLauncher, Quiver and other launchers install, start and set up the game.

    python app/make-manifest.py

The format: https://github.com/elripalda/RecompLauncher/blob/main/docs/DEVELOPERS.md
The key names and defaults come from game-patches/settings-fast.ini, so the two stay in step.
"""
import json
import pathlib
import re

root = pathlib.Path(__file__).resolve().parent.parent
keys = dict(re.findall(r'^(\w+) *= *(.*?)\s*$', (root / 'game-patches/settings-fast.ini').read_text(encoding='utf-8'), re.M))

GAME = '{data}/engine/games/ben10-120-wide'
PROGRAM = ['Ben 10 Alien Force.exe']

actions = [
    ('left_up', 'Walk Up'), ('left_down', 'Walk Down'), ('left_left', 'Walk Left'), ('left_right', 'Walk Right'),
    ('cross', 'Cross'), ('circle', 'Circle'), ('square', 'Square'), ('triangle', 'Triangle'),
    ('l1', 'L1'), ('r1', 'R1'), ('l2', 'L2'), ('r2', 'R2'), ('l3', 'L3'), ('r3', 'R3'),
    ('dpad_up', 'D-Pad Up'), ('dpad_down', 'D-Pad Down'), ('dpad_left', 'D-Pad Left'), ('dpad_right', 'D-Pad Right'),
    ('right_up', 'Right Stick Up'), ('right_down', 'Right Stick Down'), ('right_left', 'Right Stick Left'), ('right_right', 'Right Stick Right'),
    ('start', 'Start'), ('select', 'Select'),
]

manifest = {
    '$schema': 'https://recomplauncher.com/schema/recomplauncher.json',
    'format': 1,
    'name': 'Ben 10: Alien Force',
    'repo': 'flyingpengz/FullForcePort',
    'inputs': [{
        'id': 'game',
        'label': 'Your disc image (.iso or .chd) of the USA PlayStation 2 release, serial SLUS-21815.',
        'role': 'game',
        'formats': [{'type': 'file', 'extensions': ['iso', 'chd']}],
        'check': {'ids': ['SLUS-21815']},
    }, {
        'id': 'textures',
        'label': 'HD texture pack (.zip)',
        'help': 'Optional, and made by fans: download it yourself from github.com/Atreus171/Ben10-Alien-Force-PS2-HD-Textures. It needs about 1.1 GB more.',
        'role': 'other',
        'optional': True,
        'formats': [{'type': 'file', 'extensions': ['zip']}],
    }],
    # Setup runs again after every update. When nothing changed it says so at once.
    'prepare': {
        'program': PROGRAM,
        'args': ['--prepare', '--game={input:game}', '--data={data}', '--textures={input:textures}'],
        'label': 'The game, built on your PC from your disc image',
        'done': ['{data}/disc-image.txt', '{data}/engine/build/native-ben10-120-wide/ps2run.exe'],
    },
    'start': {
        'program': PROGRAM,
        'args': ['--play', '--game={input:game}', '--data={data}'],
        'opens': 'game',
    },
    'config': [{'id': 'main', 'format': 'ini', 'file': [{'path': GAME + '/keys.ini'}],
                'new': {'scale': keys['scale'], 'renderer': keys['renderer']}},
               {'id': 'app', 'format': 'ini', 'file': [{'path': '{data}/options.ini'}]}],
    'settings': [
        {'id': 'resolution', 'label': 'Resolution', 'group': 'Picture',
         'help': 'What the game draws at. Lower it if your graphics card struggles.',
         'choices': [{'label': "1x (the console's own)", 'set': {'scale': '1'}}] +
                    [{'label': '%dx' % n, 'set': {'scale': str(n)}} for n in (2, 3, 4, 5, 6, 8)],
         'defaults': {'scale': keys['scale']}},
        {'id': 'hd_textures', 'label': 'HD Textures', 'group': 'Picture', 'in': 'app',
         'help': "Needs the texture pack, chosen in the game's setup.",
         'choices': [{'label': 'On', 'set': {'hd_textures': 'on'}}, {'label': 'Off', 'set': {'hd_textures': 'off'}}],
         'defaults': {'hd_textures': 'on'}},
        {'id': 'buttons', 'label': 'Button Icons', 'group': 'Picture', 'in': 'app', 'help': 'The buttons shown in the game.',
         'choices': [{'label': 'Match Controller', 'set': {'buttons': 'auto'}}, {'label': 'Xbox', 'set': {'buttons': 'xbox'}},
                     {'label': 'PlayStation', 'set': {'buttons': 'playstation'}}],
         'defaults': {'buttons': 'auto'}},
        {'id': 'volume', 'label': 'Volume', 'group': 'Sound', 'help': "100 is the game's own loudness.",
         'slider': {'key': 'volume', 'min': 0, 'max': 100, 'step': 5, 'format': '%g'}, 'defaults': {'volume': '100'}},
        {'id': 'background', 'label': 'Mute in Background', 'group': 'Sound', 'help': 'Silent while another window is in front.',
         'choices': [{'label': 'Off', 'set': {'mute_in_background': 'off'}}, {'label': 'On', 'set': {'mute_in_background': 'on'}}],
         'defaults': {'mute_in_background': 'off'}},
        {'id': 'keys', 'label': 'Keyboard & Mouse', 'group': 'Controls', 'help': 'Controllers can be changed in the game: press F1.',
         'bindings': {
             'separator': ', ', 'max': 3,
             'names': {'Return': 'Enter', 'Escape': 'Esc', 'Shift': 'Left Shift', 'Ctrl': 'Left Ctrl', 'Alt': 'Left Alt', 'Mouse Left': 'Left Mouse',
                       'Mouse Right': 'Right Mouse', 'Mouse Middle': 'Middle Mouse', 'Mouse 4': 'Mouse X1', 'Mouse 5': 'Mouse X2'},
             'actions': [{'label': label, 'key': key} for key, label in actions]},
         'defaults': {key: keys[key] for key, _ in actions}},
    ],
    # Order matters: backups and cloud saves find an entry by its place in this list
    'saves': [GAME + '/ben10.ps2', GAME + '/keys.ini'],
    'folders': {'saves': [{'path': GAME}], 'logs': [{'path': GAME + '/logs'}]},
    'actions': [{'id': 'saves', 'label': 'Open Saves Folder', 'open': 'saves', 'help': 'The memory card (ben10.ps2), the keys and the logs.'}],
    'exit_codes': {
        '20': 'That disc image is not the USA PlayStation 2 release (SLUS-21815), or it is damaged. Pick another one on the game\'s page.',
        '21': 'The game is not built yet. Set it up again on its page.',
        '22': 'Your disc image is not where it was. Pick it again on the game\'s page.',
        '23': 'The game is built, but that texture pack cannot be used. Pick another .zip or remove it.',
    },
    'system': {
        'windows': {'version': '10.0.18362', 'graphics': {'d3d12': '12_0'}},
        'minimum': {'os': 'Windows 10 (version 1903 or later) or 11, 64-bit', 'storage': '4 GB'},
        'notes': 'For the full 120 FPS, set your monitor to 120 Hz in Windows. The game has not been played through yet: expect problems after the first level.',
    },
}
(root / 'recomplauncher.json').write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + '\n', encoding='utf-8', newline='\n')
