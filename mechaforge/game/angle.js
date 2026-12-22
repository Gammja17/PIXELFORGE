// 각도 공용 계산. 계속 도는 각도(포탑, 드릴, 보스)는 몇 바퀴든 쌓이므로 나머지(%) 대신 반올림으로 한 바퀴를 뺀다
const TAU = Math.PI * 2;
export const wrapA = (a) => a - TAU * Math.round(a / TAU);   // -π ~ π
export const angDiff = (a, b) => wrapA(a - b);               // b 에서 a 까지 가까운 쪽으로 도는 각
