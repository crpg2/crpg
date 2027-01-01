"""Fits weights w so that tanh(w . x) predicts the margins of the battles."""
import os
os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
import numpy as np


def fit(X, y, names, ridge):
    """Damped Gauss-Newton on the margins."""
    scale = X.std(0) + 1e-9
    Z = X / scale
    P = np.array([1e-3 if n == 'bots' or n.startswith('side ') else ridge for n in names])
    w, mu = np.zeros(len(names)), 1.
    cost = lambda w: ((np.tanh(Z @ w) - y) ** 2).sum() + (P * w * w).sum()
    c = cost(w)
    for _ in range(80):
        p = np.tanh(Z @ w)
        J = Z * (1 - p * p)[:, None]
        step = np.linalg.solve(J.T @ J + np.diag(P + mu), -(J.T @ (p - y) + P * w))
        n = cost(w + step)
        if n < c:
            done, w, c, mu = c - n < 1e-7 * c, w + step, n, mu / 3
            if done:
                break
        else:
            mu *= 4
            if mu > 1e8:
                break
    return w / scale
