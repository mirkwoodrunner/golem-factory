// The hands of an instrument on the HUD: the clock's two, or the steam dial's one needle
// (docs/hud-design.md §4). Worked out per art pixel, as the clockwork gear is: a rotated picture
// would leave the pixel grid.
//
// It's told where its hands are, not the time: a minute of factory time (600 ticks) doesn't divide the
// wrap of sim_tick_phase, so the hands would jump there. The node sets a turn from Core's ClockReadout
// or DialNeedle, which run on the factory's clock and stand still while it's paused.
shader_type canvas_item;

// The control's size in pixels, even both ways: the middle is the corner of four pixels.
uniform vec2 rect_px = vec2(48.0);
// Turns clockwise from straight up.
uniform float long_turn = 0.0;
uniform float short_turn = 0.0;
uniform float long_px = 17.0;
// 0 for a dial with one hand.
uniform float short_px = 0.0;
// How far a hand reaches past the middle.
uniform float tail_px = 0.0;
uniform float hub_px = 3.0;
uniform vec4 ink : source_color = vec4(0.184, 0.129, 0.110, 1.0);       // outline #2f211c
uniform vec4 hub_color : source_color = vec4(0.769, 0.584, 0.267, 1.0); // brass #c49544

varying vec2 local_px;

void vertex() {
	local_px = (UV - vec2(0.5)) * rect_px;
}

// A line two pixels wide, counted across its lesser axis so it has no gaps.
// The long hand thins to one pixel at its tip, so the two can be told apart.
bool on_hand(vec2 p, float turn, float reach, bool thins) {
	float a = turn * TAU;
	vec2 d = vec2(sin(a), -cos(a));
	float along = dot(p, d);
	if (along < -tail_px || along > reach) {
		return false;
	}
	bool steep = abs(d.y) >= abs(d.x);
	float off = steep ? p.x - p.y * d.x / d.y : p.y - p.x * d.y / d.x;
	float half_wide = !thins || along < reach * 0.7 ? 1.0 : 0.5;
	return off >= -half_wide && off < half_wide;
}

void fragment() {
	vec2 p = floor(local_px) + 0.5;
	float r = length(p);
	vec4 c = vec4(0.0);
	if (r < hub_px - 1.0) {
		c = hub_color;
	} else if (r < hub_px || on_hand(p, long_turn, long_px, true) || (short_px > 0.0 && on_hand(p, short_turn, short_px, false))) {
		c = ink;
	}
	COLOR = c * COLOR;
}
