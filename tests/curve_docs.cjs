// 用与桌面构建相同的输入检查文档中的中性灰示例，不依赖相机或 DPP。
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
require('../web/canon.js');

const root = path.resolve(__dirname, '..');
const write = process.argv.includes('--write');
const y = Uint16Array.from({length: 1024}, (_, i) => i);
const neutral = new Uint16Array(512).fill(512);

function ramp(type, peak, optimized) {
    const rgb = new Uint16Array(3072);
    Canon.create(type, peak, 10, optimized)(y, neutral, neutral, rgb);
    return y.map((_, i) => Math.round((rgb[3*i] + rgb[3*i+1] + rgb[3*i+2]) / 3));
}

function table(type) {
    const parameter = type === 3 ? '指数' : '输入亮度系数';
    const lines = [
        '| 峰值码 | ' + parameter + ' | 表项 1 | 首次满值索引 | 输入 52 | 输入 53 | 输入 512 | 暗部灰阶数 |',
        '| --- | --- | --- | --- | --- | --- | --- | --- |'
    ];
    for (const peak of Canon.peaks(type)) {
        const [, curve, coeff] = Canon.parameters(type, peak);
        const parameterValue = type === 3 ? Canon.shadowPower(type, peak) : +coeff[0].toFixed(6);
        const ramps = [ramp(type, peak, false), ramp(type, peak, true)];
        const pair = get => ramps.map(get).join(' / ');
        const values = [peak, parameterValue, curve[1], curve.indexOf(4095),
            ...[52, 53, 512].map(i => pair(line => line[i])),
            pair(line => new Set(line.slice(0, 129)).size)];
        lines.push('| ' + values.join(' | ') + ' |');
    }
    return lines.join('\n');
}

for (const type of [1, 2, 3]) {
    const file = path.join(root, 'MD', '曲线', 'Type' + type + '.md');
    const doc = fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n');
    const start = '<!-- 灰阶表开始 -->', end = '<!-- 灰阶表结束 -->';
    const begin = doc.indexOf(start), last = doc.indexOf(end);
    assert(begin >= 0 && last > begin && begin === doc.lastIndexOf(start) && last === doc.lastIndexOf(end),
        file + ' 需要一对灰阶表标记');
    const expected = doc.slice(0, begin + start.length) + '\n\n' + table(type) + '\n\n' + doc.slice(last);
    if (doc === expected) continue;
    if (!write) throw new Error(file + ' 灰阶表与当前算法不符。确认变更后运行 node tests/curve_docs.cjs --write');
    fs.writeFileSync(file, expected);
}
console.log('佳能 Type 1、2、3 的文档灰阶表已' + (write ? '同步' : '核对'));
