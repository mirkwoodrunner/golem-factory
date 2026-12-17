// A key held down, as a circle that fills clockwise from the top (docs/finale-design.md §1): the way to skip
// the finale. Worked out per art pixel, as the dial's hands are. The node sets how full it is.
shader_type canvas_item;

// The control's size in pixels, even both ways: the middle is the corner of four pixels.
uniform vec2 rect_px = vec2(32.0);
uniform float fill = 0.0;
uniform float outer_px = 15.0;
uniform float inner_px = 9.0;
uniform vec4 rim : source_color = vec4(0.184, 0.129, 0.110, 1.0);   // outline #2f211c
uniform vec4 empty : source_color = vec4(0.333, 0.235, 0.188, 1.0); // mahogany #553c30
uniform vec4 full : source_color = vec4(0.886, 0.761, 0.478, 1.0);  // brass #e2c27a

varying vec2 local_px;

void vertex() {
	local_px = (UV - vec2(0.5)) * rect_px;
}

void fragment() {
	vec2 p = floor(local_px) + 0.5;
	float r = length(p);
	vec4 c = vec4(0.0);
	if (r < outer_px && r >= inner_px) {
		float turn = fract(atan(p.x, -p.y) / TAU);
		c = r >= outer_px - 1.0 || r < inner_px + 1.0 ? rim : (turn < fill ? full : empty);
	}
	COLOR = c * COLOR;
}
