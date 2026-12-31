shader_type sky;
#include "res://Graphics/underwater.gdshaderinc"
void sky() {
    COLOR = column_light(EYEDIR);
}
