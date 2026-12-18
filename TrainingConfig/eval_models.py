"""Evaluate trained Hummingbird ONNX models in the standalone training build.

Usage: python eval_models.py <env.exe> <episodes_per_model> label=path.onnx [label=path.onnx ...]
Runs the deterministic (mean) action of each policy and reports the mean episode reward.
"""
import os
import sys
import time

import numpy as np
import onnx
import onnx.utils
from onnx.reference import ReferenceEvaluator
from mlagents_envs.environment import UnityEnvironment
from mlagents_envs.base_env import ActionTuple
from mlagents_envs.side_channel.engine_configuration_channel import EngineConfigurationChannel

exe, episodes = sys.argv[1], int(sys.argv[2])
OUT = os.environ.get("EVAL_OUT", "deterministic_continuous_actions")
print("output", OUT, flush=True)
models = [tuple(a.split("=", 1)) for a in sys.argv[3:]]
here = os.path.dirname(os.path.abspath(__file__))

ch = EngineConfigurationChannel()
env = UnityEnvironment(file_name=exe, no_graphics=True, worker_id=7, seed=1, side_channels=[ch])
try:
    ch.set_configuration_parameters(time_scale=20.0)
    env.reset()
    name = list(env.behavior_specs)[0]
    spec = env.behavior_specs[name]
    n_obs = len(spec.observation_specs)
    print("behavior", name, [o.shape for o in spec.observation_specs], spec.action_spec, flush=True)

    for label, path in models:
        # Keep only the deterministic continuous-action branch (drops the unsupported Multinomial op).
        small = os.path.join(here, label + "_" + OUT + ".onnx")
        onnx.utils.extract_model(path, small, [f"obs_{k}" for k in range(n_obs)], [OUT])
        sess = ReferenceEvaluator(small)

        env.reset()
        ep_ret, done_rets, t0 = {}, [], time.time()
        while len(done_rets) < episodes:
            dec, term = env.get_steps(name)
            for i, aid in enumerate(term.agent_id):
                done_rets.append(ep_ret.pop(aid, 0.0) + float(term.reward[i]))
            for i, aid in enumerate(dec.agent_id):
                ep_ret[aid] = ep_ret.get(aid, 0.0) + float(dec.reward[i])
            if len(dec) > 0:
                feeds = {f"obs_{k}": o.astype(np.float32) for k, o in enumerate(dec.obs)}
                act = sess.run([OUT], feeds)[0]
                env.set_actions(name, ActionTuple(
                    continuous=np.clip(act, -1, 1).astype(np.float32),
                    discrete=np.zeros((len(dec), 1), np.int32)))
            env.step()
        r = np.array(done_rets[:episodes])
        print(f"{label}: episodes={len(r)} mean={r.mean():.1f} sd={r.std(ddof=1):.1f} "
              f"min={r.min():.1f} max={r.max():.1f} time={time.time() - t0:.0f}s", flush=True)
finally:
    env.close()
