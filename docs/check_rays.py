"""Numerical reference for the lens shader. Runs in double precision, without Unity."""
import math


def trace(impact, volume, cap=0.09):
    rs = 0.65
    u = rs / 16
    v = math.sqrt(1 / impact**2 - u*u*(1-u))
    phi = 0
    worst = 0

    def acceleration(value):
        return value * (1.5 * value - 1)

    for i in range(320):
        radius = rs/u
        ds = 0.135 if volume and radius < 11 else 0.95
        h = min(cap, 0.075) if v < 0 and radius > 11 else min(cap, ds*impact*rs/radius**2)
        a = acceleration(u)
        b = acceleration(u+h*v/2)
        c = acceleration(u+h*(v+h*a/2)/2)
        d = acceleration(u+h*(v+h*b/2))
        end = u+h*(v+h*(a+b+c)/6)
        v += h*(a+2*b+2*c+d)/6
        worst = max(worst, abs((v*v+end*end*(1-end))*impact**2-1))
        if end <= 0:
            return 'sky', phi+h*u/(u-end), worst
        if end >= 1:
            return 'capture', phi, worst
        phi += h
        u = end
    raise AssertionError(f'Iteration cap at impact {impact}')


if __name__ == '__main__':
    critical = 3*math.sqrt(3)/2
    for active in (False, True):
        worst = 0
        for impact in [0.05*i for i in range(1, 321)] + [critical-0.001, critical+0.001]:
            outcome, angle, error = trace(impact, active)
            assert outcome == ('capture' if impact < critical else 'sky'), impact
            worst = max(worst, error)
        print(f'Volume {active}: 322 rays, peak relative invariant drift {worst:.3g}')
