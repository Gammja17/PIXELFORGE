// PixelForge — 픽셀 스냅 직교 카메라. engine/camera.js 이식
//
// 핵심 아이디어:
//  1) 카메라 위치를 "저해상도 픽셀 1칸" 단위로만 움직여서 렌더한다 → 정적인 물체의 픽셀이 절대 지글거리지 않음
//  2) 스냅하면서 버린 소수점 이하 오프셋(subpixel)을 기억해 두었다가,
//     마지막 업스케일 단계에서 저해상도 이미지를 그만큼 화면 픽셀 단위로 밀어준다 → 스크롤은 부드러움
namespace MechaScrap;

public class PixelCamera
{
    public V3 target, eye;
    public double yaw = Math.PI / 4, pitch = Math.PI / 6;   // Y축 회전, 내려다보는 각도
    public double viewHeight = 16;                           // 화면 세로에 보이는 월드 크기 (줌)
    public double distance = 60;
    public bool snap = true;
    public M4 view = m4.identity(), proj = m4.identity(), viewProj = m4.identity();
    public double[] subpixel = [0, 0];
    public double pixelWorld = 0.1, near = 1, far = 200;
    public V3 forward = [0, 0, -1], right = [1, 0, 0], up = [0, 1, 0];
    public bool ready;               // 한 번이라도 update 했는지 (원본의 cam.right 가 있는지 검사 자리)

    /** lowW/lowH: 렌더 타깃 크기, visibleH: 실제 화면에 보이는 저해상도 세로 픽셀 수 */
    public void update(double lowW, double lowH, double visibleH)
    {
        double pw = pixelWorld = viewHeight / visibleH;
        double cp = Math.cos(pitch), sp = Math.sin(pitch);
        V3 fwd = forward = [-Math.sin(yaw) * cp, -sp, -Math.cos(yaw) * cp];
        right = v3.norm(v3.cross(fwd, [0, 1, 0]));
        up = v3.cross(right, fwd);
        eye = v3.sub(target, v3.scale(fwd, distance));
        if (snap)
        {
            double pr = v3.dot(eye, right) / pw, pu = v3.dot(eye, up) / pw;
            double fr = pr - Math.round(pr), fu = pu - Math.round(pu);
            subpixel = [fr, fu];
            eye = v3.sub(eye, v3.add(v3.scale(right, fr * pw), v3.scale(up, fu * pw)));
        }
        else subpixel = [0, 0];
        far = distance * 2 + 40;
        view = m4.lookDir(eye, fwd);
        double hw = (lowW / 2) * pw, hh = (lowH / 2) * pw;
        proj = m4.ortho(-hw, hw, -hh, hh, near, far);
        viewProj = m4.multiply(proj, view);
        ready = true;
    }

    /** 화면 좌표(캔버스 기준 CSS 픽셀) → 월드 광선. 직교 카메라라 모든 광선의 방향이 같다 */
    public (V3 origin, V3 dir) screenRay(double cssX, double cssY, double cssW, double cssH, double scale, double dpr = 1)
    {
        double pw = pixelWorld, ox = ((cssX - cssW / 2) * dpr) / scale * pw, oy = ((cssH / 2 - cssY) * dpr) / scale * pw;
        return (v3.add(eye, v3.add(v3.scale(right, ox), v3.scale(up, oy))), forward);
    }

    /** 화면 기준 입력(x: 오른쪽, y: 위쪽)을 지면 위 이동 방향으로 변환 */
    public V3 groundDirection(double x, double y)
    {
        var f = v3.norm([forward[0], 0, forward[2]]);
        var r = v3.norm([right[0], 0, right[2]]);
        return v3.add(v3.scale(r, x), v3.scale(f, y));
    }
}
