"""Paths and settings of the battles, shared by the scripts."""
import os

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
RESULTS = os.path.abspath(os.environ.get('CRPG_CAPTAIN_RESULTS') or os.path.join(REPO, '..', 'crpg-captain-results'))
THREADS = int(os.environ.get('CRPG_CAPTAIN_THREADS', '0'), 16)
BOTS, DISTANCE = 200, 80
