//! Optional arcade glide. Speed-dependent lift adapted from iMex6K's FlyingCarsGTAVI
//! (MIT, see FlyingCars-LICENSE.txt). No lasting gravity or collision changes.

/// Start with actual road speed. Use the camera as the steering input. Cap total
/// speed before splitting it into horizontal and vertical components so repeated
/// calls with measured 3D speed cannot create energy from lift.
pub(super) fn glide(
    speed: f32,
    heading: [f32; 3],
    throttle: bool,
    brake: bool,
    elapsed_ms: u64,
) -> Option<[f32; 3]> {
    if !speed.is_finite() || speed < 16.0 || !heading.iter().all(|v| v.is_finite()) {
        return None;
    }
    let dt = elapsed_ms.min(100) as f32 * 0.001;
    let accel = if brake {
        -18.0
    } else if throttle {
        11.0
    } else {
        0.0
    };
    let speed = (speed + accel * dt).clamp(0.0, 65.0);
    let lift = 9.81 * (speed / 22.0).powi(2).min(1.6);
    let up = if brake {
        -3.0
    } else {
        (lift - 4.0).clamp(0.0, 10.0)
    };
    let level = (speed * speed - up * up).sqrt();
    Some([heading[0] * level, heading[1] * level, up])
}

#[cfg(test)]
mod tests {
    use super::*;
    const NORTH: [f32; 3] = [0., 1., 0.];
    #[test]
    fn checks_takeoff_and_invalid_inputs() {
        for speed in [15.99, f32::NAN, f32::INFINITY] {
            assert!(glide(speed, NORTH, true, false, 10).is_none());
        }
        assert!(glide(30., [f32::NAN; 3], false, false, 10).is_none());
        assert!(glide(16., NORTH, false, false, 10).unwrap()[2] > 0.);
    }
    #[test]
    fn steering_lift_and_braking_are_bounded() {
        let magnitude = |v: [f32; 3]| v.iter().map(|x| x * x).sum::<f32>().sqrt();
        let v = glide(30., NORTH, false, false, 16).unwrap();
        assert_eq!(v[0], 0.);
        assert!(v[2] > 0. && (magnitude(v) - 30.).abs() < 0.001);
        let b = glide(30., NORTH, true, true, 1000).unwrap();
        assert!(b[2] < 0. && (magnitude(b) - 28.2).abs() < 0.001);
        assert!(magnitude(glide(90., NORTH, true, false, 100).unwrap()) < 65.01);
    }
}
