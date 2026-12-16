// A plume of smoke from a chimney (docs/city-backdrop-design.md §4): one square quad a plume, a MultiMesh
// for every chimney in the city and another for the workshop's two stacks. The puffs leave the mouth, at
// the quad's foot, grow, lean east on the wind and thin out.
//
// Each puff's age is the global sim_tick_phase, so the smoke stops with the clock and runs at its speed.
// Not unshaded: the houses it rises from wear the room's tint, and so does it. No lamp reaches it.
shader_type canvas_item;

// Ticks since the last wrap (Core's TickVisuals.TickPhase).
global uniform float sim_tick_phase;
// 0 under Reduced motion: the plume hangs still.
global uniform float sim_motion;

// Core's TickVisuals.SmokeRiseTicks: a puff's life. It divides the phase's wrap.
uniform float rise_ticks = 128.0;
// The mouth in the quad, from its centre.
uniform vec2 mouth = vec2(-40.0, 84.0);
uniform float rise_px = 140.0;
uniform float lean_px = 52.0;
uniform float small_px = 5.0;
uniform float large_px = 17.0;
uniform float thickness = 0.5;
uniform vec4 lit : source_color = vec4(0.604, 0.553, 0.522, 1.0);   // iron #9a8d85
uniform vec4 shade : source_color = vec4(0.416, 0.384, 0.380, 1.0); // iron #6a6261

const int PUFFS = 9;

// INSTANCE_CUSTOM: r where in its life the plume starts, 0 to 1, so no two chimneys puff together.
varying flat float start;
varying vec2 local_px;

void vertex() {
	local_px = VERTEX;
	start = INSTANCE_CUSTOM.r;
}

void fragment() {
	vec2 p = floor(local_px) + 0.5 - mouth;
	float life = sim_tick_phase / rise_ticks * sim_motion;
	float thick = 0.0;
	float light = 0.0;
	for (int i = 0; i < PUFFS; i++) {
		float age = fract(life + start + float(i) / float(PUFFS));
		float odd = fract(sin(float(i) * 12.9898 + floor(start * 64.0) * 4.1414) * 43.7585);
		vec2 centre = vec2(lean_px * age * age + (odd - 0.5) * large_px * age * 1.5, -rise_px * age);
		float radius = mix(small_px, large_px, sqrt(age)) * (0.8 + 0.4 * odd);
		vec2 from = p - floor(centre);
		if (dot(from, from) < radius * radius) {
			// Whole steps of thickness, as the art has whole tones: full, then thinner to nothing.
			float here = ceil((1.0 - age) * 4.0) / 4.0 * min(1.0, age * 24.0);
			if (here > thick) {
				thick = here;
				light = dot(from, vec2(-0.6, -0.8)) > radius * 0.15 ? 1.0 : 0.0;
			}
		}
	}
	// Times what came in: the node's own tint, which dims the city and fades the workshop's roof.
	COLOR *= vec4(mix(shade.rgb, lit.rgb, light), thick * thickness);
}
