# Hummingbird Nectar Race (MM806 Assignment 4)

A Unity ML-Agents project: a hummingbird agent is trained with reinforcement learning (PPO) to find flowers and drink their nectar, and a game lets a human player race the trained AI hummingbird.

## Requirements
- Unity 6000.3.22f1 (Universal Render Pipeline)
- ML-Agents package 4.2.0 (installed automatically from `Packages/manifest.json`)

## Run the game
1. Open this folder in Unity Hub (Add → Add project from disk).
2. Open `Assets/Hummingbird/Scenes/FlowerIsland.unity` and press Play.
3. Controls: W/A/S/D move, E/C up/down, arrow keys turn, Shift for precision, hold Space to fly to the nearest flower.

## Contents
- `Assets/Hummingbird/Scripts` – agent, flower, game manager and UI scripts
- `Assets/Hummingbird/Scenes` – `Training.unity` (four islands) and `FlowerIsland.unity` (the game)
- `Assets/Hummingbird/NNModel/Hummingbird.onnx` – trained model used by the AI (2.0 million steps)
- `TrainingConfig/` – ML-Agents training configurations (baseline, curriculum, longer training) and the model evaluation script
- `MM806 Assignment 4.pdf` – the report

## Training
```
mlagents-learn TrainingConfig/hummingbird.yaml --run-id=hummingbird
```
