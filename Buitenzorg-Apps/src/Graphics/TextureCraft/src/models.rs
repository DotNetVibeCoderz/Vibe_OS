//! Models that this port adds to the ones of the engine.

use std::f32::consts::{PI, TAU};

use texturecraft_geom::Mesh;
use texturecraft_geom::glam::{Mat4, Quat, Vec2, Vec3};

/// A profile (radius, height) turned around the Y axis, moved by `place`. The texture runs around in x and along the profile in y.
fn lathe(profile: &[(f32, f32)], turns: usize, place: Mat4, material: &str) -> Option<Mesh> {
    let mut along = vec![0.0f32];
    for w in profile.windows(2) {
        along.push(along.last()? + (w[1].0 - w[0].0).hypot(w[1].1 - w[0].1));
    }
    let long = *along.last()?;
    let (mut at, mut normals, mut uvs, mut ix) = (Vec::new(), Vec::new(), Vec::new(), Vec::new());
    for (i, (r, y)) in profile.iter().enumerate() {
        let (a, b) = (profile[i.saturating_sub(1)], profile[(i + 1).min(profile.len() - 1)]);
        let side = Vec2::new(-(b.1 - a.1), b.0 - a.0).normalize_or(Vec2::X);
        for j in 0..=turns {
            let (sin, cos) = (j as f32 / turns as f32 * TAU).sin_cos();
            at.push(place.transform_point3(Vec3::new(sin * r, *y, cos * r)));
            normals.push(place.transform_vector3(Vec3::new(sin * side.x, side.y, cos * side.x)).normalize());
            uvs.push(Vec2::new(0.01 + 0.98 * j as f32 / turns as f32, 0.01 + 0.98 * along[i] / long));
        }
    }
    let row = turns as u32 + 1;
    for i in 0..profile.len() as u32 - 1 {
        for j in 0..turns as u32 {
            let a = i * row + j;
            for t in [[a, a + row, a + 1], [a + 1, a + row, a + row + 1]] {
                let p = t.map(|k| at[k as usize]);
                if (p[1] - p[0]).cross(p[2] - p[0]).length_squared() > 1e-14 {
                    ix.extend(t);
                }
            }
        }
    }
    let mut m = Mesh::from_parts(at, Some(normals), uvs, ix, material).ok()?;
    m.compute_tangents();
    Some(m)
}

/// A smooth curve through `points`, with `n` steps between two of them.
fn smooth(points: &[(f32, f32)], n: usize) -> Vec<(f32, f32)> {
    let p = |i: i32| points[i.clamp(0, points.len() as i32 - 1) as usize];
    let mut out = Vec::new();
    for i in 0..points.len() as i32 - 1 {
        let (a, b, c, d) = (p(i - 1), p(i), p(i + 1), p(i + 2));
        for k in 0..n {
            let t = k as f32 / n as f32;
            let f = |a: f32, b: f32, c: f32, d: f32| 0.5 * (2.0 * b + (c - a) * t + (2.0 * a - 5.0 * b + 4.0 * c - d) * t * t + (3.0 * b - a - 3.0 * c + d) * t * t * t);
            out.push((f(a.0, b.0, c.0, d.0).max(0.0), f(a.1, b.1, c.1, d.1)));
        }
    }
    out.push(*points.last().unwrap_or(&(0.0, 0.0)));
    out
}

/// A kendi, the Indonesian water jug: a round belly with a neck, and a spout with its own texture set.
pub fn kendi() -> Option<Mesh> {
    let body = smooth(
        &[
            (0.0, 1.28), (0.16, 1.27), (0.2, 1.2), (0.17, 1.08), (0.21, 1.0), (0.24, 0.93), (0.2, 0.86), (0.17, 0.72), (0.2, 0.52), (0.44, 0.36), (0.74, 0.1), (0.84, -0.2), (0.76, -0.52), (0.52, -0.76),
            (0.44, -0.84), (0.52, -0.94), (0.5, -1.0), (0.0, -1.0),
        ],
        7,
    );
    let spout = smooth(&[(0.0, 0.62), (0.055, 0.62), (0.085, 0.58), (0.08, 0.5), (0.11, 0.3), (0.2, 0.1), (0.3, -0.08), (0.34, -0.2)], 7);
    let tilt = Mat4::from_rotation_translation(Quat::from_rotation_z(-PI * 0.3), Vec3::new(0.62, 0.12, 0.0));
    let mut m = lathe(&body, 96, Mat4::IDENTITY, "Badan")?;
    m.append(&lathe(&spout, 48, tilt, "Corong")?).ok()?;
    Some(m)
}
