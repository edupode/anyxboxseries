//! Geometry mods share: where the camera looks, what is near, what the player points at, how to move something
//! somewhere. Positions are `[x, y, z]` in metres, the game's axes (z up).

fn sub(a: [f32; 3], b: [f32; 3]) -> [f32; 3] {
    [a[0] - b[0], a[1] - b[1], a[2] - b[2]]
}

fn dot(a: [f32; 3], b: [f32; 3]) -> f32 {
    a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
}

/// The unit vector the camera looks along, from its rotation in degrees (pitch, roll, yaw) as
/// GET_GAMEPLAY_CAM_ROT gives it.
pub fn cam_dir(rot: [f32; 3]) -> [f32; 3] {
    let (p, y) = (rot[0].to_radians(), rot[2].to_radians());
    [-y.sin() * p.cos(), y.cos() * p.cos(), p.sin()]
}

/// Whether `to` is within `r` metres of `from`, leaving out what stands right on it (the player itself).
pub fn within(from: [f32; 3], to: [f32; 3], r: f32) -> bool {
    let d = sub(to, from);
    let d2 = dot(d, d);
    d2 > 0.25 && d2 <= r * r
}

/// The index of the point closest to `from` within `reach` metres (the spot itself left out).
pub fn nearest(from: [f32; 3], points: &[[f32; 3]], reach: f32) -> Option<usize> {
    points
        .iter()
        .enumerate()
        .filter(|(_, p)| within(from, **p, reach))
        .min_by(|a, b| {
            let (da, db) = (sub(*a.1, from), sub(*b.1, from));
            dot(da, da).total_cmp(&dot(db, db))
        })
        .map(|(i, _)| i)
}

/// The index of the point the camera at `cam`, looking along the unit vector `dir`, points at: ahead, within
/// `range` metres and `cone_deg` degrees of the line of sight, the one closest to that line.
pub fn in_sight(cam: [f32; 3], dir: [f32; 3], points: &[[f32; 3]], range: f32, cone_deg: f32) -> Option<usize> {
    let min_cos = cone_deg.to_radians().cos();
    points
        .iter()
        .enumerate()
        .filter_map(|(i, p)| {
            let d = sub(*p, cam);
            let len = dot(d, d).sqrt();
            if len < 0.5 || len > range {
                return None;
            }
            let cos = dot(d, dir) / len;
            (cos >= min_cos).then_some((i, cos))
        })
        .max_by(|a, b| a.1.total_cmp(&b.1))
        .map(|(i, _)| i)
}

/// A velocity that takes something at `pos` to `target`: `gain` times the gap (so it slows as it gets there),
/// never faster than `cap` metres a second.
pub fn toward(pos: [f32; 3], target: [f32; 3], gain: f32, cap: f32) -> [f32; 3] {
    let d = sub(target, pos);
    let v = [d[0] * gain, d[1] * gain, d[2] * gain];
    let speed = dot(v, v).sqrt();
    if speed > cap && speed > 0.0 {
        let k = cap / speed;
        [v[0] * k, v[1] * k, v[2] * k]
    } else {
        v
    }
}
