// A layout held over the floor (docs/layouts-design.md §2): each sprite in shades of one colour, the
// one its piece was drawn with. Multiplying a copper depot by grey left it brown, so gold, grey and
// red couldn't be told apart. A piece is drawn with its state in COLOR.r (0 built, 0.5 short, 1 blocked),
// so the red can pulse without 256 pieces being drawn again each frame.
shader_type canvas_item;

uniform vec4 built = vec4(1.0);
uniform vec4 short_of = vec4(1.0);
uniform vec4 blocked = vec4(1.0);

varying flat vec4 tint;

void vertex() {
	tint = COLOR.r < 0.25 ? built : COLOR.r < 0.75 ? short_of : blocked;
}

void fragment() {
	vec4 sprite = texture(TEXTURE, UV);
	float light = dot(sprite.rgb, vec3(0.299, 0.587, 0.114));
	COLOR = vec4(tint.rgb * min(0.3 + 1.3 * light, 1.15), sprite.a * tint.a);
}
