<template>
    <view class="task-queue-page">
        <!-- 顶部导航栏 -->
        <view class="page-header">
            <view class="header-left" @click="goBack">
                <text class="back-icon">&#x25C0;</text>
            </view>
            <text class="page-title">任务队列管理</text>
            <view class="header-right" @click="refreshTaskQueue">
                <text class="refresh-icon">&#x21BB;</text>
            </view>
        </view>

        <!-- 设备信息 -->
        <view class="device-info-card">
            <text class="device-name">{{ deviceName }}</text>
            <text class="device-status" :class="isOnline ? 'online' : 'offline'">{{ isOnline ? '在线' : '离线' }}</text>
        </view>

        <!-- 主内容区 -->
        <view class="main-content">
            <!-- 可选任务区域 -->
            <view class="task-section">
                <view class="section-header">
                    <text class="section-title">可选任务</text>
                    <text class="section-hint">{{ selectedQueueIndex !== -1 ? '可插入选中项上方' : '点击按钮添加' }}</text>
                </view>
                <scroll-view scroll-y class="task-grid">
                    <view 
                        v-for="(task, index) in availableTasks" 
                        :key="task.value"
                        :class="['task-card', isTaskSelected(task.value) ? 'selected' : '']"
                    >
                        <view class="item-index">{{ index + 1 }}</view>
                        <view class="item-content">
                            <text class="task-label">{{ task.label }}</text>
                        </view>
                        <view class="item-actions">
                            <view v-if="selectedQueueIndex !== -1" class="action-btn insert-btn" @click="addTaskToSelectedAbove(task)">
                                <text class="action-icon">&#x2191;</text>
                            </view>
                            <view class="action-btn top-btn" @click="addTaskToTop(task)">
                                <text class="action-icon">&#x21E7;</text>
                            </view>
                            <view class="action-btn bottom-btn" @click="addTaskToBottom(task)">
                                <text class="action-icon">&#x21E9;</text>
                            </view>
                            <view v-if="isTaskSelected(task.value)" class="action-btn remove-btn" @click="removeTaskByValue(task.value)">
                                <text class="action-icon remove-icon">&#x2716;</text>
                            </view>
                        </view>
                    </view>
                </scroll-view>
            </view>

            <!-- 当前队列区域 -->
            <view class="task-section">
                <view class="section-header">
                    <text class="section-title">当前队列</text>
                    <text class="section-hint">点击选中，再点目标位置插入</text>
                </view>

                <view v-if="loadingTaskQueue" class="loading-container">
                    <view class="loading-spinner"></view>
                    <text class="loading-text">正在获取任务队列...</text>
                </view>

                <view v-else-if="currentTaskQueue.length === 0" class="empty-container">
                    <text class="empty-icon">&#x1F4CB;</text>
                    <text class="empty-text">暂无任务，请从上方添加</text>
                </view>

                <view v-else class="queue-list">
                    <view class="queue-list-content">
                        <view 
                            v-for="(task, index) in currentTaskQueue" 
                            :key="task.id || index"
                            :class="[
                                'queue-item', 
                                selectedQueueIndex === index ? 'selected' : '', 
                                draggingIndex === index ? 'dragging' : '', 
                                dragOverIndex === index && draggingIndex !== -1 && draggingIndex !== index ? 'drag-over' : ''
                            ]"
                            @click="selectQueueItem(index)"
                            :style="draggingIndex === index ? draggingStyle : {}"
                        >
                            <view 
                                class="drag-handle"
                                @touchstart.stop="handleTouchStart($event, index)"
                                @touchmove.stop.prevent="handleTouchMove($event, index)"
                                @touchend.stop="handleTouchEnd($event, index)"
                                @touchcancel.stop="handleTouchEnd($event, index)"
                                @click.stop
                            >&#x2630;</view>
                            <view class="item-index">{{ index + 1 }}</view>
                            <view class="item-content">
                                <text class="item-name">{{ task.name }}</text>
                            </view>
                            <view class="item-actions">
                                <view class="action-btn delete-btn" @click.stop="removeTask(index)">
                                    <text class="action-icon">&#x2716;</text>
                                </view>
                            </view>
                        </view>
                    </view>
                </view>
            </view>
        </view>

        <!-- 底部操作栏 -->
        <view class="bottom-bar">
            <view class="btn-secondary" @click="goBack">
                <text class="btn-text">取消</text>
            </view>
            <view class="btn-primary" @click="saveTaskQueue">
                <text class="btn-text">保存并发送</text>
            </view>
        </view>
    </view>
</template>

<script>
import api from '../../utils/api.js';

export default {
    data() {
        return {
            deviceKey: '',
            deviceName: '',
            isOnline: true,
            device: null,
            currentTaskQueue: [],
            loadingTaskQueue: false,
            availableTasks: [
                { label: '开启', value: '开启' },
                { label: '选区', value: '选区' },
                { label: '登陆', value: '登陆' },
                { label: '轻享补全', value: '轻享补全' },
                { label: '福利', value: '福利' },
                { label: '检测提醒', value: '检测提醒' },
                { label: '退出队伍', value: '退出队伍' },
                { label: '邀请入队', value: '邀请入队' },
                { label: '帮派签到', value: '帮派签到' },
                { label: '秘境降妖', value: '秘境降妖' },
                { label: '三副本', value: '三副本' },
                { label: '三副本2', value: '三副本2' },
                { label: '出售商品', value: '出售商品' },
                { label: '回家烹饪', value: '回家烹饪' },
                { label: '宠物寿命', value: '宠物寿命' },
                { label: '商品摆摊', value: '商品摆摊' },
                { label: '师门', value: '师门' },
                { label: '三界奇缘', value: '三界奇缘' },
                { label: '趣闻鉴赏', value: '趣闻鉴赏' },
                { label: '领取挂机', value: '领取挂机' },
                { label: '捉鬼', value: '捉鬼' },
                { label: '科举考试', value: '科举考试' },
                { label: '押镖', value: '押镖' },
                { label: '宝图任务', value: '宝图任务' },
                { label: '使用宝图', value: '使用宝图' },
                { label: '领取活动', value: '领取活动' },
                { label: '活动校验', value: '活动校验' },
                { label: '第二轮', value: '第二轮' },
                { label: '帮派任务', value: '帮派任务' },
                { label: '补充血蓝', value: '补充血蓝' },
                { label: '召唤灵乐园', value: '召唤灵乐园' },
                { label: '勇闯迷魂塔', value: '勇闯迷魂塔' },
                { label: '风云竞技场', value: '风云竞技场' },
                { label: '门派争霸', value: '门派争霸' },
                { label: '决战华山', value: '决战华山' },
                { label: '百草谷', value: '百草谷' },
                { label: '完成检测', value: '完成检测' },
                { label: '环装换装', value: '环装换装' },
                { label: '新手试炼', value: '新手试炼' }
            ],
            taskQueueEnumMap: {
                0: 'None',
                1: '开启',
                2: '选区',
                3: '登陆',
                4: '轻享补全',
                5: '福利',
                6: '检测提醒',
                7: '退出队伍',
                8: '邀请入队',
                9: '帮派签到',
                10: '秘境降妖',
                11: '三副本',
                12: '三副本2',
                13: '出售商品',
                14: '回家烹饪',
                15: '宠物寿命',
                16: '商品摆摊',
                17: '师门',
                18: '三界奇缘',
                19: '趣闻鉴赏',
                20: '领取挂机',
                21: '捉鬼',
                22: '科举考试',
                23: '押镖',
                24: '宝图任务',
                25: '使用宝图',
                26: '领取活动',
                27: '活动校验',
                28: '第二轮',
                29: '帮派任务',
                30: '补充血蓝',
                31: '召唤灵乐园',
                32: '勇闯迷魂塔',
                33: '风云竞技场',
                34: '门派争霸',
                35: '决战华山',
                36: '百草谷',
                37: '完成检测',
                38: '环装换装',
                39: '新手试炼'
            },
            selectedQueueIndex: -1,
            draggingIndex: -1,
            dragOverIndex: -1,
            dragStartY: 0,
            dragCurrentY: 0,
            draggingItemHeight: 0,
            queueListRect: null,

        };
    },

    computed: {
        isDragging() {
            return this.draggingIndex !== -1;
        },

        draggingStyle() {
            const deltaY = this.dragCurrentY - this.dragStartY;
            return {
                transform: `translateY(${deltaY}px) scale(1.05)`,
                zIndex: 100,
                opacity: 0.95,
                boxShadow: '0 10rpx 40rpx rgba(0,0,0,0.4)'
            };
        }
    },

    async onLoad(options) {
        if (options.deviceKey) {
            this.deviceKey = options.deviceKey;
        }
        if (options.deviceName) {
            this.deviceName = decodeURIComponent(options.deviceName);
        }
        if (options.isOnline !== undefined) {
            this.isOnline = options.isOnline === 'true';
        }
        
        await this.loadDeviceInfo();
        this.loadCurrentTaskQueue();
    },

    onUnload() {
    },

    methods: {
        goBack() {
            uni.navigateBack();
        },

        async loadDeviceInfo() {
            try {
                const userId = uni.getStorageSync('userId');
                if (!userId) {
                    uni.showToast({ title: '请先登录', icon: 'none' });
                    return;
                }

                const clients = await api.getClients(userId, this.deviceKey);
                const clientStatuses = await api.getClientStatuses(userId, this.deviceKey);

                const client = clients.find(c => (c.ClientId || c.clientId) === this.deviceKey || String(c.Id || c.id) === String(this.deviceKey));
                if (client) {
                    const clientId = client.Id || client.id;
                    const clientStatus = clientStatuses.find(cs => cs.ClientId === clientId || cs.clientId === clientId);

                    this.device = {
                        client: client,
                        deviceKey: client.ClientId || client.clientId,
                        statusText: (client.IsActive || client.isActive) ? '在线' : '离线',
                        deviceName: client.ClientName || client.clientName,
                        clientStatus: clientStatus
                    };
                }
            } catch (e) {
            }
        },

        async refreshTaskQueue() {
            uni.showLoading({ title: '刷新中...' });
            await this.loadCurrentTaskQueue();
            uni.hideLoading();
        },

        async loadCurrentTaskQueue() {
            this.currentTaskQueue = [];
            this.selectedQueueIndex = -1;
            this.loadingTaskQueue = true;

            try {
                await this.fetchTaskQueue();

                if (this.currentTaskQueue.length === 0) {
                    await this.requestClientResend();
                    await this.fetchTaskQueue();
                }
            } catch (e) {
            } finally {
                this.loadingTaskQueue = false;
            }
        },

        async fetchTaskQueue() {
            this.currentTaskQueue = [];
            const screenshotData = this.device?.clientStatus?.Screenshot || this.device?.clientStatus?.screenshot;
            
            if (screenshotData) {
                try {
                    const taskQueue = JSON.parse(screenshotData);
                    if (Array.isArray(taskQueue)) {
                        taskQueue.forEach((task, index) => {
                            let taskName = '';
                            const nameValue = task.Name !== undefined ? task.Name : task.name;
                            if (nameValue !== undefined) {
                                if (typeof nameValue === 'number') {
                                    taskName = this.taskQueueEnumMap[nameValue] || '';
                                } else {
                                    taskName = String(nameValue);
                                }
                            }
                            this.currentTaskQueue.push({
                                id: Date.now() + index,
                                name: taskName
                            });
                        });
                    }
                } catch (e) {
                }
            }
        },

        async requestClientResend() {
            try {
                await api.sendCommand(this.deviceKey, '重新发送任务队列');
                await new Promise(resolve => setTimeout(resolve, 2000));
                
                const userId = uni.getStorageSync('userId');
                const statuses = await api.getClientStatuses(userId, this.deviceKey);
                if (statuses && statuses.length > 0) {
                    const status = statuses.find(s => s.clientId === this.device?.client?.id);
                    if (status) {
                        this.device.clientStatus = status;
                    }
                }
            } catch (e) {
            }
        },

        isTaskSelected(taskValue) {
            return this.currentTaskQueue.some(t => t.name === taskValue);
        },

        selectQueueItem(index) {
            if (this.draggingIndex !== -1) return;
            
            // 如果已有选中项且点击的不是当前选中项，将选中项移动到目标位置之前
            if (this.selectedQueueIndex !== -1 && this.selectedQueueIndex !== index) {
                const selectedIndex = this.selectedQueueIndex;
                const selectedItem = this.currentTaskQueue.splice(selectedIndex, 1)[0];
                
                // 删除后，如果目标索引大于选中索引，需要减 1
                let targetIndex = index;
                if (index > selectedIndex) {
                    targetIndex = index - 1;
                }
                
                // 插入到目标位置之前
                this.currentTaskQueue.splice(targetIndex, 0, selectedItem);
                this.selectedQueueIndex = targetIndex;
                return;
            }
            
            // 否则切换选中状态
            this.selectedQueueIndex = this.selectedQueueIndex === index ? -1 : index;
        },

        addTaskToTop(task) {
            this.currentTaskQueue.unshift({
                id: Date.now() + Math.random(),
                name: task.value
            });
            this.selectedQueueIndex = 0;
        },

        addTaskToBottom(task) {
            this.currentTaskQueue.push({
                id: Date.now() + Math.random(),
                name: task.value
            });
            this.selectedQueueIndex = this.currentTaskQueue.length - 1;
        },

        addTaskToSelectedAbove(task) {
            if (this.selectedQueueIndex === -1) {
                this.addTaskToTop(task);
                return;
            }
            this.currentTaskQueue.splice(this.selectedQueueIndex, 0, {
                id: Date.now() + Math.random(),
                name: task.value
            });
        },

        removeTaskByValue(taskValue) {
            const index = this.currentTaskQueue.findIndex(t => t.name === taskValue);
            if (index > -1) {
                this.currentTaskQueue.splice(index, 1);
                if (this.selectedQueueIndex === index) {
                    this.selectedQueueIndex = -1;
                } else if (this.selectedQueueIndex > index) {
                    this.selectedQueueIndex--;
                }
            }
        },

        removeTask(index) {
            this.currentTaskQueue.splice(index, 1);
            if (this.selectedQueueIndex === index) {
                this.selectedQueueIndex = -1;
            } else if (this.selectedQueueIndex > index) {
                this.selectedQueueIndex--;
            }
        },

        // 拖拽相关
        handleTouchStart(e, index) {
            this.startDrag(e, index);
            if (uni.vibrateShort) {
                uni.vibrateShort({ type: 'light' });
            }
        },

        handleTouchMove(e, index) {
            if (this.draggingIndex === -1) return;
            
            if (e.preventDefault) {
                e.preventDefault();
            }
            
            const touchY = e.touches[0].clientY;
            this.dragCurrentY = touchY;
            
            this.calculateDragOverIndex(touchY);
        },

        handleTouchEnd(e, index) {
            if (this.draggingIndex !== -1) {
                if (this.dragOverIndex !== -1 && this.dragOverIndex !== this.draggingIndex) {
                    const item = this.currentTaskQueue.splice(this.draggingIndex, 1)[0];
                    this.currentTaskQueue.splice(this.dragOverIndex, 0, item);
                    this.selectedQueueIndex = this.dragOverIndex;
                }
                
                this.draggingIndex = -1;
                this.dragOverIndex = -1;
                this.dragStartY = 0;
                this.dragCurrentY = 0;
                this.draggingItemHeight = 0;
            }
        },

        startDrag(e, index) {
            this.draggingIndex = index;
            this.dragOverIndex = index;
            this.dragStartY = e.touches[0].clientY;
            this.dragCurrentY = e.touches[0].clientY;
            this.selectedQueueIndex = index;
            
            this.getQueueListRect(() => {
                this.getItemHeight(index);
            });
        },

        getQueueListRect(callback) {
            if (typeof document !== 'undefined') {
                setTimeout(() => {
                    const listEl = document.querySelector('.queue-list');
                    if (listEl) {
                        const rect = listEl.getBoundingClientRect();
                        this.queueListRect = {
                            top: rect.top,
                            bottom: rect.bottom,
                            left: rect.left,
                            right: rect.right,
                            width: rect.width,
                            height: rect.height
                        };
                    }
                    if (callback) callback();
                }, 0);
            } else {
                const query = uni.createSelectorQuery().in(this);
                query.select('.queue-list').boundingClientRect(rect => {
                    this.queueListRect = rect;
                    if (callback) callback();
                }).exec();
            }
        },

        getItemHeight(index) {
            if (typeof document !== 'undefined') {
                setTimeout(() => {
                    const items = document.querySelectorAll('.queue-item');
                    if (items && items[index]) {
                        this.draggingItemHeight = items[index].getBoundingClientRect().height;
                    }
                }, 0);
            } else {
                const query = uni.createSelectorQuery().in(this);
                query.selectAll('.queue-item').boundingClientRect(rects => {
                    if (rects && rects[index]) {
                        this.draggingItemHeight = rects[index].height;
                    }
                }).exec();
            }
        },

        calculateDragOverIndex(touchY) {
            if (this.currentTaskQueue.length === 0) return;
            if (!this.queueListRect) return;
            
            const itemHeight = this.draggingItemHeight || 85;
            const listTop = this.queueListRect.top;
            const listBottom = this.queueListRect.bottom;
            const maxIndex = Math.max(0, this.currentTaskQueue.length - 1);
            let newIndex;
            
            if (touchY <= listTop) {
                newIndex = 0;
            } else if (touchY >= listBottom) {
                newIndex = maxIndex;
            } else {
                const relativeY = touchY - listTop;
                newIndex = Math.floor(relativeY / itemHeight);
                newIndex = Math.max(0, Math.min(newIndex, maxIndex));
            }
            
            if (newIndex !== this.dragOverIndex) {
                this.dragOverIndex = newIndex;
            }
        },

        getTaskEnumValue(taskName) {
            for (const [key, value] of Object.entries(this.taskQueueEnumMap)) {
                if (value === taskName) {
                    return parseInt(key);
                }
            }
            return 0;
        },

        async saveTaskQueue() {
            uni.showLoading({ title: '保存中...' });

            try {
                const taskQueueJson = JSON.stringify(this.currentTaskQueue.map(t => ({
                    Name: this.getTaskEnumValue(t.name),
                    Executed: false
                })));

                const result = await api.updateTaskQueue(this.deviceKey, taskQueueJson);

                if (result.success || result.Success) {
                    uni.showToast({
                        title: '任务队列已更新',
                        icon: 'success'
                    });
                    setTimeout(() => {
                        uni.navigateBack();
                    }, 1500);
                } else {
                    uni.showToast({
                        title: '保存失败',
                        icon: 'none'
                    });
                }
            } catch (e) {
                uni.showToast({
                    title: '保存失败',
                    icon: 'none'
                });
            } finally {
                uni.hideLoading();
            }
        }
    }
};
</script>

<style scoped>
.task-queue-page {
    min-height: 100vh;
    background: linear-gradient(135deg, #1a1a2e 0%, #16213e 50%, #0f3460 100%);
    padding-bottom: 120rpx;
}

/* 顶部导航栏 */
.page-header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    padding: 20rpx 30rpx;
    background: rgba(255, 255, 255, 0.05);
    backdrop-filter: blur(10px);
}

.header-left, .header-right {
    width: 80rpx;
    height: 80rpx;
    display: flex;
    align-items: center;
    justify-content: center;
}

.back-icon, .refresh-icon {
    font-size: 32rpx;
    color: #4a90d9;
}

.page-title {
    font-size: 36rpx;
    font-weight: bold;
    color: #fff;
}

/* 设备信息卡片 */
.device-info-card {
    margin: 20rpx 30rpx;
    padding: 30rpx;
    background: rgba(255, 255, 255, 0.08);
    border-radius: 20rpx;
    display: flex;
    justify-content: space-between;
    align-items: center;
}

.device-name {
    font-size: 32rpx;
    color: #fff;
    font-weight: bold;
}

.device-status {
    font-size: 24rpx;
    padding: 8rpx 20rpx;
    border-radius: 20rpx;
}

.device-status.online {
    background: rgba(76, 175, 80, 0.3);
    color: #4caf50;
}

.device-status.offline {
    background: rgba(255, 152, 0, 0.3);
    color: #ff9800;
}

/* 主内容区 */
.main-content {
    padding: 0 30rpx;
}

.task-section {
    margin-bottom: 30rpx;
    background: rgba(255, 255, 255, 0.05);
    border-radius: 20rpx;
    padding: 30rpx;
}

.section-header {
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-bottom: 20rpx;
}

.section-title {
    font-size: 30rpx;
    font-weight: bold;
    color: #fff;
}

.section-hint {
    font-size: 24rpx;
    color: #888;
}

/* 可选任务网格 */
.task-grid {
    display: flex;
    flex-direction: column;
    gap: 15rpx;
    max-height: 500rpx;
}

.task-card {
    width: 100%;
    padding: 20rpx;
    background: rgba(255, 255, 255, 0.08);
    border-radius: 12rpx;
    display: flex;
    align-items: center;
    justify-content: space-between;
    position: relative;
    transition: all 0.2s;
}

.task-card:active {
    transform: scale(0.98);
}

.task-card.selected {
    background: rgba(74, 144, 217, 0.4);
    border: 2rpx solid #4a90d9;
}

.task-label {
    font-size: 26rpx;
    color: #fff;
    text-align: center;
}

/* 加载状态 */
.loading-container {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    padding: 60rpx 0;
}

.loading-spinner {
    width: 60rpx;
    height: 60rpx;
    border: 4rpx solid rgba(74, 144, 217, 0.3);
    border-top-color: #4a90d9;
    border-radius: 50%;
    animation: spin 1s linear infinite;
}

@keyframes spin {
    to { transform: rotate(360deg); }
}

.loading-text {
    font-size: 26rpx;
    color: #888;
    margin-top: 20rpx;
}

/* 空状态 */
.empty-container {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    padding: 60rpx 0;
}

.empty-icon {
    font-size: 80rpx;
    margin-bottom: 20rpx;
}

.empty-text {
    font-size: 26rpx;
    color: #666;
}

/* 当前队列列表 */
.queue-list {
}

.queue-list-content {
    display: flex;
    flex-direction: column;
}

.queue-item {
    display: flex;
    align-items: center;
    padding: 20rpx;
    background: rgba(255, 255, 255, 0.05);
    border-radius: 12rpx;
    margin-bottom: 15rpx;
    position: relative;
    transition: transform 0.3s ease, background 0.2s, box-shadow 0.2s, border-color 0.2s;
    border: 2rpx solid transparent;
}

.queue-item.selected {
    background: rgba(74, 144, 217, 0.25);
    border: 2rpx solid #4a90d9;
    box-shadow: 0 0 20rpx rgba(74, 144, 217, 0.3);
}

.queue-item.dragging {
    background: rgba(74, 144, 217, 0.6);
    border: 2rpx solid #4a90d9;
    position: relative;
    box-shadow: 0 10rpx 40rpx rgba(0,0,0,0.4);
    transition: none;
}

.queue-item.drag-over {
    border-top: 4rpx solid #4a90d9;
    padding-top: 16rpx;
}

.drag-handle {
    width: 50rpx;
    height: 50rpx;
    display: flex;
    align-items: center;
    justify-content: center;
    font-size: 24rpx;
    color: #888;
    margin-right: 10rpx;
    background: rgba(255, 255, 255, 0.08);
    border-radius: 8rpx;
    transition: all 0.2s;
}

.drag-handle:active {
    background: rgba(74, 144, 217, 0.3);
    color: #4a90d9;
}

.item-index {
    width: 50rpx;
    height: 50rpx;
    background: rgba(74, 144, 217, 0.3);
    border-radius: 50%;
    display: flex;
    align-items: center;
    justify-content: center;
    font-size: 24rpx;
    color: #4a90d9;
    font-weight: bold;
    margin-right: 20rpx;
}

.item-content {
    flex: 1;
}

.item-name {
    font-size: 28rpx;
    color: #fff;
}

.item-actions {
    display: flex;
    gap: 10rpx;
}

.action-btn {
    width: 50rpx;
    height: 50rpx;
    background: rgba(255, 255, 255, 0.1);
    border-radius: 8rpx;
    display: flex;
    align-items: center;
    justify-content: center;
}

.action-btn:active {
    background: rgba(255, 255, 255, 0.2);
}

.action-btn.delete-btn {
    background: rgba(244, 67, 54, 0.2);
}

.action-btn.delete-btn:active {
    background: rgba(244, 67, 54, 0.4);
}

.action-btn.insert-btn {
    background: rgba(156, 39, 176, 0.25);
}

.action-btn.top-btn {
    background: rgba(255, 193, 7, 0.25);
}

.action-btn.bottom-btn {
    background: rgba(76, 175, 80, 0.25);
}

.action-btn.remove-btn {
    background: rgba(244, 67, 54, 0.2);
}

.action-icon {
    font-size: 24rpx;
    color: #fff;
}

.delete-btn .action-icon {
    color: #f44336;
}

.remove-icon {
    color: #f44336;
}

/* 底部操作栏 */
.bottom-bar {
    position: fixed;
    bottom: 0;
    left: 0;
    right: 0;
    display: flex;
    gap: 20rpx;
    padding: 20rpx 30rpx;
    background: rgba(26, 26, 46, 0.95);
    backdrop-filter: blur(10px);
    border-top: 1rpx solid rgba(255, 255, 255, 0.1);
}

.btn-secondary, .btn-primary {
    flex: 1;
    height: 90rpx;
    border-radius: 15rpx;
    display: flex;
    align-items: center;
    justify-content: center;
}

.btn-secondary {
    background: rgba(255, 255, 255, 0.1);
}

.btn-primary {
    background: linear-gradient(135deg, #4a90d9 0%, #357abd 100%);
}

.btn-text {
    font-size: 30rpx;
    color: #fff;
    font-weight: bold;
}
</style>
