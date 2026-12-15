// Extracted PM only from mobile-rvc f0.hpp + f0.cpp. MIT, Copyright (c) 2026 nasuiyile
#pragma once
#include <vector>
#include <complex>
#include <functional>
#include <stdexcept>
namespace rvc {
struct PitchAcParams {
  double time_step = 0.0;  // s; <= 0: 0.75 / pitch_floor
  double pitch_floor = 75.0;
  double pitch_ceiling = 600.0;
  int max_candidates = 15;
  double silence_threshold = 0.03;
  double voicing_threshold = 0.45;
  double octave_cost = 0.01;
  double octave_jump_cost = 0.35;
  double voiced_unvoiced_cost = 0.14;
};

// Frequencies of the frames on the best path (0 = unvoiced). t1: time of the first frame (s,
// samples are at (i + 0.5) / sr). Empty when the signal is shorter than one analysis window.
std::vector<double> pitch_ac(const double* x, size_t n, double sr, const PitchAcParams& p, double* t1 = nullptr);

namespace {

constexpr double kPi = 3.141592653589793238462643383279502884;
constexpr double kLog2e = 1.442695040888963407359924681001892137;
inline double log2_(double x) { return std::log(x) * kLog2e; }

// In-place radix-2 complex FFT in double precision (forward: e^{-i...}).
class DFFT {
 public:
  explicit DFFT(int n) : n_(n), tw_(n / 2), rev_(n) {
    for (int i = 0; i < n / 2; ++i) tw_[i] = std::polar(1.0, -2.0 * kPi * i / n);
    int bits = 0;
    while ((1 << bits) < n) ++bits;
    for (int i = 0; i < n; ++i) {
      int r = 0;
      for (int b = 0; b < bits; ++b)
        if (i & (1 << b)) r |= 1 << (bits - 1 - b);
      rev_[i] = r;
    }
  }
  void forward(std::complex<double>* a) const {
    for (int i = 0; i < n_; ++i)
      if (i < rev_[i]) std::swap(a[i], a[rev_[i]]);
    for (int len = 2; len <= n_; len <<= 1) {
      const int step = n_ / len, half = len / 2;
      for (int i = 0; i < n_; i += len)
        for (int j = 0; j < half; ++j) {
          const std::complex<double> u = a[i + j], v = a[i + j + half] * tw_[static_cast<size_t>(j) * step];
          a[i + j] = u + v;
          a[i + j + half] = u - v;
        }
    }
  }

 private:
  int n_;
  std::vector<std::complex<double>> tw_;
  std::vector<int> rev_;
};

// Autocorrelation of a real signal x[0..m) for lags 0..maxlag via |FFT|^2 (n >= m + maxlag, so
// the circular result equals the linear one).
void autocorr(const DFFT& fft, int n, const double* x, int m, int maxlag, std::vector<std::complex<double>>& buf, double* r) {
  for (int i = 0; i < n; ++i) buf[i] = {i < m ? x[i] : 0.0, 0.0};
  fft.forward(buf.data());
  for (int i = 0; i < n; ++i) buf[i] = {std::norm(buf[i]), 0.0};
  fft.forward(buf.data());  // the power spectrum is real and even: forward == inverse * n
  for (int k = 0; k <= maxlag; ++k) r[k] = buf[k].real() / n;
}

// Windowed sinc interpolation of y at the fractional position x. Positions are counted from 1
// (y[0] is position 1), as in Boersma's description; depth = number of samples used per side.
double interp_sinc(const double* y, long n, double x, long depth) {
  if (n < 1) return NAN;
  if (x > n) return y[n - 1];
  if (x < 1) return y[0];
  const long ml = static_cast<long>(std::floor(x)), mr = ml + 1;
  if (x == ml) return y[ml - 1];
  depth = std::min(depth, mr - 1);
  depth = std::min(depth, n - ml);
  if (depth <= 0) return y[static_cast<long>(std::floor(x + 0.5)) - 1];
  if (depth == 1) return y[ml - 1] + (x - ml) * (y[mr - 1] - y[ml - 1]);
  if (depth == 2) {  // cubic, near the ends
    const double yl = y[ml - 1], yr = y[mr - 1];
    const double dyl = 0.5 * (yr - y[ml - 2]), dyr = 0.5 * (y[mr] - yl);
    const double fl = x - ml, fr = mr - x;
    return yl * fr + yr * fl - fl * fr * (0.5 * (dyr - dyl) + (fl - 0.5) * (dyl + dyr - 2 * (yr - yl)));
  }
  // sinc weighted by a raised-cosine window that reaches zero one sample beyond the last tap;
  // the per-tap angles are advanced by rotation
  double sum = 0.0;
  auto side = [&](long from, long to, long step, double dist, double span) {
    double a = kPi * dist, half_sin = 0.5 * std::sin(a);
    const double aw = a / span, daw = kPi / span;
    double c = std::cos(aw), s = std::sin(aw);
    const double cd = std::cos(daw), sd = std::sin(daw);
    for (long i = from; i != to + step; i += step) {
      sum += y[i - 1] * (half_sin / a * (1.0 + c));
      a += kPi;
      const double c2 = c * cd - s * sd;
      s = c * sd + s * cd;
      c = c2;
      half_sin = -half_sin;
    }
  };
  const long left = mr - depth, right = ml + depth;
  side(ml, left, -1, x - ml, x - left + 1);
  side(mr, right, 1, mr - x, right - x + 1);
  return sum;
}

// Brent's minimisation on [a, b] (golden section + parabolic steps). Returns the abscissa; fmin
// gets the function value there.
double brent_min(const std::function<double(double)>& f, double a, double b, double tol, double* fmin) {
  const double golden = 1.0 - 0.6180339887498948482045868343656381177;
  const double sqrt_eps = std::sqrt(2.220446049250313e-16);
  double v = a + golden * (b - a), fv = f(v);
  double x = v, w = v, fx = fv, fw = fv;
  for (int iter = 0; iter < 60; ++iter) {
    const double range = b - a, mid = 0.5 * (a + b);
    const double tol_act = sqrt_eps * std::fabs(x) + tol / 3;
    if (std::fabs(x - mid) + range / 2 <= 2 * tol_act) break;
    double step = golden * (x < mid ? b - x : a - x);
    if (std::fabs(x - w) >= tol_act) {
      const double t = (x - w) * (fx - fv);
      double q = (x - v) * (fx - fw);
      double p = (x - v) * q - (x - w) * t;
      q = 2 * (q - t);
      if (q > 0) p = -p;
      else q = -q;
      if (std::fabs(p) < std::fabs(step * q) && p > q * (a - x + 2 * tol_act) && p < q * (b - x - 2 * tol_act)) step = p / q;
    }
    if (std::fabs(step) < tol_act) step = step > 0 ? tol_act : -tol_act;
    const double t = x + step, ft = f(t);
    if (ft <= fx) {
      if (t < x) b = x;
      else a = x;
      v = w; fv = fw;
      w = x; fw = fx;
      x = t; fx = ft;
    } else {
      if (t < x) a = t;
      else b = t;
      if (ft <= fw || w == x) {
        v = w; fv = fw;
        w = t; fw = ft;
      } else if (ft <= fv || v == x || v == w) {
        v = t; fv = ft;
      }
    }
  }
  *fmin = fx;
  return x;
}

// Peak of the sinc-interpolated y near the integer position ix (1-based); *x_out gets its position.
double refine_peak(const double* y, long n, long ix, long depth, double* x_out) {
  if (ix <= 1) { *x_out = 1; return y[0]; }
  if (ix >= n) { *x_out = static_cast<double>(n); return y[n - 1]; }
  double fmin = 0;
  *x_out = brent_min([&](double x) { return -interp_sinc(y, n, x, depth); }, ix - 1, ix + 1, 1e-10, &fmin);
  return -fmin;
}

struct Candidate {
  double f = 0, s = 0;
};

}  // namespace

std::vector<double> pitch_ac(const double* x, size_t nx, double sr, const PitchAcParams& p, double* t1_out) {
  const double dx = 1.0 / sr;
  const double floor_hz = p.pitch_floor, periods = 3.0, interp_depth = 0.5;
  double ceiling = p.pitch_ceiling;
  long maxn = p.max_candidates;
  if (maxn < ceiling / floor_hz) maxn = static_cast<long>(std::floor(ceiling / floor_hz));
  const double dt = p.time_step > 0 ? p.time_step : periods / floor_hz / 4.0;

  // the longest period: local mean over one period to either side, local peak over half of one
  const long nsamp_period = static_cast<long>(std::floor(1.0 / dx / floor_hz));
  const long half_period = nsamp_period / 2 + 1;
  if (ceiling > 0.5 / dx) ceiling = 0.5 / dx;
  // analysis window: 3 periods of the floor, an even number of samples
  const double win_dur = periods / floor_hz;
  long nwin = static_cast<long>(std::floor(win_dur / dx));
  const long half_win = nwin / 2 - 1;
  if (half_win < 2) throw std::runtime_error("pitch: analysis window too short");
  nwin = half_win * 2;
  long max_lag = static_cast<long>(std::floor(nwin / periods)) + 2;
  if (max_lag > nwin) max_lag = nwin;

  // as many frames as fit, centred in the signal
  const double duration = dx * static_cast<double>(nx);
  if (win_dur > duration) return {};
  const long nframes = static_cast<long>(std::floor((duration - win_dur) / dt)) + 1;
  const double x1 = 0.5 * dx;
  const double mid = x1 - 0.5 * dx + 0.5 * duration;
  const double t1 = mid - 0.5 * (static_cast<double>(nframes) * dt) + 0.5 * dt;
  if (t1_out) *t1_out = t1;
  std::vector<double> out(static_cast<size_t>(nframes), 0.0);

  double mean = 0;
  for (size_t i = 0; i < nx; ++i) mean += x[i];
  mean /= static_cast<double>(nx);
  double global_peak = 0;
  for (size_t i = 0; i < nx; ++i) global_peak = std::max(global_peak, std::fabs(x[i] - mean));
  if (global_peak == 0.0) return out;

  int nfft = 1;
  while (nfft < nwin * (1 + interp_depth)) nfft *= 2;
  const long B = static_cast<long>(std::floor(nwin * interp_depth));  // lags kept for interpolation
  DFFT fft(nfft);
  std::vector<std::complex<double>> buf(static_cast<size_t>(nfft));

  std::vector<double> window(static_cast<size_t>(nwin));
  for (long i = 0; i < nwin; ++i) window[i] = 0.5 - 0.5 * std::cos((i + 1) * 2 * kPi / (nwin + 1));
  std::vector<double> wr(static_cast<size_t>(B + 1));
  autocorr(fft, nfft, window.data(), static_cast<int>(nwin), static_cast<int>(B), buf, wr.data());
  for (long k = B; k >= 0; --k) wr[k] /= wr[0];

  std::vector<std::vector<Candidate>> cands(static_cast<size_t>(nframes));
  std::vector<double> intensity(static_cast<size_t>(nframes), 0.0);
  std::vector<double> frame(static_cast<size_t>(nwin)), ac(static_cast<size_t>(B + 1));
  std::vector<double> r(static_cast<size_t>(2 * B + 1));  // lags -B..B; r[B + k] = lag k
  std::vector<long> imax(static_cast<size_t>(maxn));
  const double vt = p.voicing_threshold, oc = p.octave_cost;

  for (long f = 0; f < nframes; ++f) {
    const double t = t1 + static_cast<double>(f) * dt;
    // samples are numbered from 1 here: sample i lies at x1 + (i - 1) dx
    const long left = static_cast<long>(std::floor((t - x1) / dx)) + 1, right = left + 1;
    long a = right - nsamp_period, b = left + nsamp_period;
    if (a < 1 || b > static_cast<long>(nx)) throw std::runtime_error("pitch: frame outside the signal");
    double local_mean = 0;
    for (long i = a; i <= b; ++i) local_mean += x[i - 1];
    local_mean /= static_cast<double>(2 * nsamp_period);
    a = right - half_win;
    for (long j = 0; j < nwin; ++j) frame[j] = (x[a - 1 + j] - local_mean) * window[j];

    double local_peak = 0;
    const long p0 = std::max(1L, half_win + 1 - half_period), p1 = std::min(nwin, half_win + half_period);
    for (long j = p0; j <= p1; ++j) local_peak = std::max(local_peak, std::fabs(frame[j - 1]));
    intensity[f] = local_peak > global_peak ? 1.0 : local_peak / global_peak;

    std::vector<Candidate>& c = cands[f];
    c.assign(1, Candidate{});  // the unvoiced candidate, always present
    if (local_peak == 0.0) continue;

    autocorr(fft, nfft, frame.data(), static_cast<int>(nwin), static_cast<int>(B), buf, ac.data());
    r[B] = 1.0;
    for (long k = 1; k <= B; ++k) r[B + k] = r[B - k] = ac[k] / (ac[0] * wr[k]);
    const double* rl = r.data() + B;  // rl[k] = lag k
    const long rn = 2 * B + 1;        // r as a 1-based sequence: lag k at position k + B + 1

    for (long i = 2; i < max_lag && i < B; ++i) {
      if (!(rl[i] > 0.5 * vt && rl[i] > rl[i - 1] && rl[i] >= rl[i + 1])) continue;
      // parabolic estimate of the lag, strength from the sinc-interpolated correlation
      const double dr = 0.5 * (rl[i + 1] - rl[i - 1]);
      const double d2r = 2.0 * rl[i] - rl[i - 1] - rl[i + 1];
      const double freq = 1.0 / dx / (i + dr / d2r);
      double strength = interp_sinc(r.data(), rn, 1.0 / dx / freq + B + 1, 30);
      if (strength > 1.0) strength = 1.0 / strength;  // short windows overshoot: reflect around 1
      long place = -1;
      if (static_cast<long>(c.size()) < maxn) {
        place = static_cast<long>(c.size());
        c.push_back(Candidate{});
      } else {
        // replace the weakest, with a bias for high frequencies (octave cost)
        double weakest = 2.0;
        for (long k = 1; k < maxn; ++k) {
          const double ls = c[k].s - oc * log2_(floor_hz / c[k].f);
          if (ls < weakest) {
            weakest = ls;
            place = k;
          }
        }
        if (strength - oc * log2_(floor_hz / freq) <= weakest) place = -1;
      }
      if (place >= 0) {
        c[place] = Candidate{freq, strength};
        imax[place] = i;
      }
    }
    // refine each peak on the sinc-interpolated correlation
    for (size_t k = 1; k < c.size(); ++k) {
      double xm = 0;
      double ym = refine_peak(r.data(), rn, imax[k] + B + 1, c[k].f > 0.3 / dx ? 700 : 70, &xm);
      xm -= B + 1;
      c[k].f = 1.0 / dx / xm;
      if (ym > 1.0) ym = 1.0 / ym;
      c[k].s = ym;
    }
  }

  // best path (Viterbi): candidate strengths minus voicing and octave-jump transition costs
  const double step_corr = 0.01 / dt;
  const double ojc = p.octave_jump_cost * step_corr, vuc = p.voiced_unvoiced_cost * step_corr;
  auto voiced = [&](double f) { return f > 0.0 && f < ceiling; };
  std::vector<std::vector<double>> delta(static_cast<size_t>(nframes));
  std::vector<std::vector<long>> psi(static_cast<size_t>(nframes));
  for (long f = 0; f < nframes; ++f) {
    double uv = p.silence_threshold <= 0 ? 0.0 : 2.0 - intensity[f] / (p.silence_threshold / (1.0 + vt));
    uv = vt + (uv > 0 ? uv : 0.0);
    const std::vector<Candidate>& c = cands[f];
    delta[f].resize(c.size());
    psi[f].assign(c.size(), 0);
    for (size_t k = 0; k < c.size(); ++k) delta[f][k] = voiced(c[k].f) ? c[k].s - oc * log2_(ceiling / c[k].f) : uv;
  }
  for (long f = 1; f < nframes; ++f) {
    const std::vector<Candidate>&pc = cands[f - 1], &cc = cands[f];
    const std::vector<double>& pd = delta[f - 1];
    std::vector<double> cur(cc.size());
    for (size_t k2 = 0; k2 < cc.size(); ++k2) {
      const double f2 = cc[k2].f;
      const bool v2 = voiced(f2);
      double best = -1e30;
      long arg = 0;
      for (size_t k1 = 0; k1 < pc.size(); ++k1) {
        const double f1 = pc[k1].f;
        const bool v1 = voiced(f1);
        const double cost = !v2 ? (v1 ? vuc : 0.0) : (!v1 ? vuc : ojc * std::fabs(log2_(f1 / f2)));
        const double val = pd[k1] - cost + delta[f][k2];
        if (val > best) {
          best = val;
          arg = static_cast<long>(k1);
        }
      }
      cur[k2] = best;
      psi[f][k2] = arg;
    }
    delta[f] = cur;
  }
  long place = 0;
  {
    const std::vector<double>& d = delta[nframes - 1];
    double best = d[0];
    for (size_t k = 1; k < d.size(); ++k)
      if (d[k] > best) {
        best = d[k];
        place = static_cast<long>(k);
      }
  }
  for (long f = nframes - 1; f >= 0; --f) {
    out[f] = cands[f][place].f;
    place = psi[f][place];
  }
  return out;
}

}
