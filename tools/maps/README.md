# Maps

Generates scenes without the editor.

- `scene.py` writes the files of a scene: `terrain.bin`, `flora.bin`, `navmesh.bin` and `scene.xscene`. An existing scene is the template: its atmosphere, ground layers and some entities are copied.
- `captain_riverplain.py` is the map `crpg_captain_riverplain`. The numbers to tune are at the top and in `compute_side`. It refuses to write a map where a team is closer to a flag, soldiers would have to swim or part of the ground can't be reached.

```
pip install -r requirements.txt
python captain_riverplain.py --preview map.png
python captain_riverplain.py
```

`MB_CLIENT_PATH` must be set, and the cRPG maps must be installed for the template.

The scene goes in `SceneObj` of the `cRPG` module of the game. Generating it again overwrites changes made in the editor.

Each run gives the scene a new revision, and clients can only join a server that has the same one: the server and the clients need the files of the same run.

Keep the versions of `requirements.txt`: with another version of NumPy, the same seed can give other hills and trees.

To add a map to the rotation of captain mode, add it to `ds_config_crpg_captain_maps.txt`.
