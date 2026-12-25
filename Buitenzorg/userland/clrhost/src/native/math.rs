//! `<math.h>`, by the `libm` crate (musl's functions in Rust).

use core::ffi::{c_int, c_long};

use super::libc::{functions, Function};

macro_rules! one {
    ($($name:ident $narrow:ident),*) => { $(
        extern "C" fn $name(x: f64) -> f64 { libm::$name(x) }
        extern "C" fn $narrow(x: f32) -> f32 { libm::$narrow(x) }
    )* };
}
macro_rules! two {
    ($($name:ident $narrow:ident),*) => { $(
        extern "C" fn $name(x: f64, y: f64) -> f64 { libm::$name(x, y) }
        extern "C" fn $narrow(x: f32, y: f32) -> f32 { libm::$narrow(x, y) }
    )* };
}
one!(
    acos acosf, acosh acoshf, asin asinf, asinh asinhf, atan atanf, atanh atanhf, cbrt cbrtf, ceil ceilf, cos cosf, cosh coshf, erf erff, erfc erfcf, exp expf,
    exp10 exp10f, exp2 exp2f, expm1 expm1f, fabs fabsf, floor floorf, j0 j0f, j1 j1f, lgamma lgammaf, log logf, log10 log10f, log1p log1pf, log2 log2f, rint rintf,
    round roundf, sin sinf, sinh sinhf, sqrt sqrtf, tan tanf, tanh tanhf, tgamma tgammaf, trunc truncf, y0 y0f, y1 y1f
);
two!(
    atan2 atan2f, copysign copysignf, fdim fdimf, fmax fmaxf, fmin fminf, fmod fmodf, hypot hypotf, nextafter nextafterf, pow powf, remainder remainderf
);

extern "C" fn fma(x: f64, y: f64, z: f64) -> f64 {
    libm::fma(x, y, z)
}
extern "C" fn fmaf(x: f32, y: f32, z: f32) -> f32 {
    libm::fmaf(x, y, z)
}
extern "C" fn ldexp(x: f64, n: c_int) -> f64 {
    libm::ldexp(x, n)
}
extern "C" fn ldexpf(x: f32, n: c_int) -> f32 {
    libm::ldexpf(x, n)
}
extern "C" fn scalbln(x: f64, n: c_long) -> f64 {
    libm::ldexp(x, n.clamp(-9999, 9999) as c_int)
}
extern "C" fn ilogb(x: f64) -> c_int {
    libm::ilogb(x)
}
extern "C" fn logb(x: f64) -> f64 {
    if x == 0.0 { f64::NEG_INFINITY } else if x.is_finite() { libm::ilogb(x) as f64 } else { x * x }
}
unsafe extern "C" fn frexp(x: f64, exponent: *mut c_int) -> f64 {
    let (part, e) = libm::frexp(x);
    *exponent = e;
    part
}
unsafe extern "C" fn frexpf(x: f32, exponent: *mut c_int) -> f32 {
    let (part, e) = libm::frexpf(x);
    *exponent = e;
    part
}
unsafe extern "C" fn modf(x: f64, whole: *mut f64) -> f64 {
    let (part, w) = libm::modf(x);
    *whole = w;
    part
}
unsafe extern "C" fn modff(x: f32, whole: *mut f32) -> f32 {
    let (part, w) = libm::modff(x);
    *whole = w;
    part
}
unsafe extern "C" fn sincos(x: f64, s: *mut f64, c: *mut f64) {
    (*s, *c) = libm::sincos(x);
}
unsafe extern "C" fn sincosf(x: f32, s: *mut f32, c: *mut f32) {
    (*s, *c) = libm::sincosf(x);
}
unsafe extern "C" fn lgamma_r(x: f64, sign: *mut c_int) -> f64 {
    let (value, s) = libm::lgamma_r(x);
    *sign = s;
    value
}
extern "C" fn lround(x: f64) -> c_long {
    libm::round(x) as c_long
}
extern "C" fn lroundf(x: f32) -> c_long {
    libm::roundf(x) as c_long
}
extern "C" fn lrint(x: f64) -> c_long {
    libm::rint(x) as c_long
}
extern "C" fn lrintf(x: f32) -> c_long {
    libm::rintf(x) as c_long
}
extern "C" fn isnan(x: f64) -> c_int {
    x.is_nan() as c_int
}
extern "C" fn isinf(x: f64) -> c_int {
    if x.is_infinite() { x.signum() as c_int } else { 0 }
}
extern "C" fn finite(x: f64) -> c_int {
    x.is_finite() as c_int
}
extern "C" fn signbit(x: f64) -> c_int {
    x.is_sign_negative() as c_int
}
/// The rounding mode is always to nearest, and nothing is ever raised.
extern "C" fn zero() -> c_int {
    0
}

pub static FUNCTIONS: &[Function] = functions![
    acos, acosf, acosh, acoshf, asin, asinf, asinh, asinhf, atan, atanf, atanh, atanhf, cbrt, cbrtf, ceil, ceilf, cos, cosf, cosh, coshf, erf, erff, erfc, erfcf,
    exp, expf, exp10, exp10f, "pow10" => exp10, exp2, exp2f, expm1, expm1f, fabs, fabsf, floor, floorf, j0, j0f, j1, j1f, lgamma, lgammaf, "gamma" => lgamma,
    log, logf, log10, log10f, log1p, log1pf, log2, log2f, rint, rintf, "nearbyint" => rint, "nearbyintf" => rintf, "roundeven" => rint, round, roundf,
    sin, sinf, sinh, sinhf, sqrt, sqrtf, tan, tanf, tanh, tanhf, tgamma, tgammaf, trunc, truncf, y0, y0f, y1, y1f,
    atan2, atan2f, copysign, copysignf, fdim, fdimf, fmax, fmaxf, fmin, fminf, fmod, fmodf, hypot, hypotf, nextafter, nextafterf, pow, powf, remainder, remainderf,
    "drem" => remainder, fma, fmaf, ldexp, ldexpf, "scalbn" => ldexp, "scalbnf" => ldexpf, scalbln, ilogb, logb, frexp, frexpf, modf, modff, sincos, sincosf, lgamma_r,
    lround, "llround" => lround, lroundf, "llroundf" => lroundf, lrint, "llrint" => lrint, lrintf, "llrintf" => lrintf,
    isnan, "__isnan" => isnan, isinf, "__isinf" => isinf, finite, "__finite" => finite, "__signbit" => signbit,
    "__exp_finite" => exp, "__log_finite" => log, "__pow_finite" => pow, "__log10_finite" => log10, "__log2_finite" => log2, "__exp2_finite" => exp2,
    "__acos_finite" => acos, "__asin_finite" => asin, "__atan2_finite" => atan2, "__fmod_finite" => fmod, "__sqrt_finite" => sqrt,
    "fegetround" => zero, "fesetround" => zero, "feclearexcept" => zero, "fetestexcept" => zero, "feraiseexcept" => zero, "feholdexcept" => zero,
    "fesetenv" => zero, "feupdateenv" => zero, "fegetenv" => zero,
];
